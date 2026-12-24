// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import type { Env } from "./http.ts";

/** Archive reviewed plays and leading scores. D1 keeps the durable source until retention expires. */
export async function maintainArchives(env: Env): Promise<void> {
    if (!env.REPLAYS) return;
    const now = Date.now();
    const expired = await env.DB.prepare("SELECT object_key FROM replay_objects WHERE expires<=? LIMIT 100")
        .bind(now)
        .all<{ object_key: string }>();
    if (expired.results.length) {
        await env.REPLAYS.delete(expired.results.map((row) => row.object_key));
        await env.DB.batch(
            expired.results.map((row) =>
                env.DB.prepare("DELETE FROM replay_objects WHERE object_key=? AND expires<=?").bind(
                    row.object_key,
                    now,
                ),
            ),
        );
    }
    const rounds = await env.DB.prepare(
        `SELECT r.id,r.player,r.style,r.size,r.seed,r.points,t.traces,t.expire_at
    FROM rounds r JOIN round_replays t ON t.round_id=r.id WHERE t.expire_at>? AND
    NOT EXISTS(SELECT 1 FROM replay_objects WHERE object_key='words/'||r.player||'/'||r.id)
    AND (r.review=1 OR (SELECT COUNT(*) FROM (SELECT 1 FROM rounds s WHERE s.style=r.style AND s.board_key=r.board_key AND s.size=r.size AND s.finished IS NOT NULL AND s.review=0 AND s.points>r.points LIMIT 100))<100)
    ORDER BY r.finished LIMIT 12`,
    )
        .bind(now)
        .all<{
            id: string;
            player: string;
            style: string;
            size: number;
            seed: string;
            points: number;
            traces: string;
            expire_at: number;
        }>();
    for (const row of rounds.results) {
        const key = "words/" + row.player + "/" + row.id;
        await env.REPLAYS.put(
            key,
            JSON.stringify({
                style: row.style,
                size: row.size,
                seed: row.seed,
                points: row.points,
                traces: JSON.parse(row.traces),
            }),
            { httpMetadata: { contentType: "application/json" } },
        );
        await track(env, key, row.player, row.expire_at);
    }
    const arcade = await env.DB.prepare(
        `SELECT a.id,a.player,c.part,c.content,c.expires FROM arcade_runs a JOIN arcade_chunks c ON c.run=a.id
    WHERE a.finished IS NOT NULL AND c.expires>? AND NOT EXISTS(SELECT 1 FROM replay_objects WHERE object_key='arcade/'||a.player||'/'||a.id||'/'||c.part)
    AND (a.review=1 OR (SELECT COUNT(*) FROM (SELECT 1 FROM arcade_runs s WHERE s.kind=a.kind AND COALESCE(s.week,'')=COALESCE(a.week,'') AND s.finished IS NOT NULL AND s.review=0 AND s.points>a.points LIMIT 100))<100)
    ORDER BY a.finished,c.part LIMIT 12`,
    )
        .bind(now)
        .all<{ id: string; player: string; part: number; content: string; expires: number }>();
    for (const row of arcade.results) {
        const key = "arcade/" + row.player + "/" + row.id + "/" + row.part;
        const bytes = Uint8Array.from(atob(row.content), (c) => c.charCodeAt(0));
        await env.REPLAYS.put(key, bytes);
        await track(env, key, row.player, row.expires);
    }
}

async function track(env: Env, key: string, player: string, expires: number) {
    // Account deletion racing an object write still creates a deletion job.
    await env.DB.prepare(
        `INSERT INTO replay_objects(object_key,player,expires) VALUES(?,?,CASE WHEN EXISTS(SELECT 1 FROM players WHERE id=?) THEN ? ELSE 0 END)
    ON CONFLICT(object_key) DO UPDATE SET expires=MIN(replay_objects.expires,excluded.expires)`,
    )
        .bind(key, player, player, expires)
        .run();
}
