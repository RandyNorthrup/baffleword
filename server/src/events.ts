// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { ApiError, rankedSeed, respond, sign, uuidv7, type Env } from "./http.ts";
import { deal, durationMs, type Size } from "./rules.ts";
import { dictionaryHash } from "./rounds.ts";

interface Tournament {
    id: string;
    name: string;
    size: Size;
    opens: number;
    closes: number;
    seed1: string;
    seed2: string;
    seed3: string;
}
const DAY = 86400000;

export async function current(env: Env): Promise<Tournament> {
    const date = new Date();
    const opens = Date.UTC(
        date.getUTCFullYear(),
        date.getUTCMonth(),
        date.getUTCDate() - ((date.getUTCDay() + 6) % 7),
    );
    const id = new Date(opens).toISOString().slice(0, 10);
    const week = Math.floor(opens / (7 * DAY));
    const size = ([4, 5, 6] as const)[week % 3];
    const seeds = await Promise.all(
        [1, 2, 3].map(async (stage) =>
            (await rankedSeed(env, "event/" + id + "/" + stage, size)).toString(16).padStart(16, "0"),
        ),
    );
    await env.DB.prepare(
        "INSERT OR IGNORE INTO events(id,name,opens,closes,size,seed1,seed2,seed3) VALUES(?,?,?,?,?,?,?,?)",
    )
        .bind(id, "Weekly Word Cup", opens, opens + 7 * DAY, size, ...seeds)
        .run();
    return (await env.DB.prepare("SELECT * FROM events WHERE id=?").bind(id).first<Tournament>())!;
}

export async function events(env: Env, player: string) {
    const e = await current(env);
    const stages = await env.DB.prepare(
        "SELECT stage,points,started,finished FROM rounds WHERE player=? AND event=? ORDER BY stage",
    )
        .bind(player, e.id)
        .all();
    const history = await env.DB.prepare(
        "SELECT id,name,size,opens,closes FROM events ORDER BY opens DESC LIMIT 12",
    ).all();
    return respond({
        id: e.id,
        name: e.name,
        size: e.size,
        opens: e.opens,
        closes: e.closes,
        stages: stages.results,
        history: history.results,
    });
}

export async function eventRanks(env: Env, id: string) {
    const scores = await env.DB.prepare(
        `SELECT p.handle,SUM(r.points) AS points,COUNT(*) AS boards,SUM(r.word_count) AS words,
     ROW_NUMBER() OVER(ORDER BY SUM(r.points) DESC,COUNT(*) DESC,SUM(r.last_ms),MAX(r.finished),p.id) AS rank
    FROM rounds r JOIN players p ON p.id=r.player WHERE event=? AND finished IS NOT NULL AND review=0
    GROUP BY p.id ORDER BY rank LIMIT 100`,
    )
        .bind(id)
        .all();
    return respond({ entries: scores.results });
}

export async function enterEvent(env: Env, id: string, player: string, stage: unknown) {
    const e = await current(env);
    if (id !== e.id || (stage !== 1 && stage !== 2 && stage !== 3))
        throw new ApiError(400, "Choose a board in the current event.");
    const now = Date.now();
    if (now + durationMs(e.size) > e.closes)
        throw new ApiError(409, "This event is closing before a full board can finish.");
    const seed = stage === 1 ? e.seed1 : stage === 2 ? e.seed2 : e.seed3;
    const rid = uuidv7();
    const inserted = await env.DB.prepare(
        "INSERT OR IGNORE INTO rounds(id,player,style,size,seed,board_key,started,event,stage) VALUES(?,?,'tournament',?,?,?,?,?,?)",
    )
        .bind(rid, player, e.size, seed, e.id, now, id, stage)
        .run();
    if (!inserted.meta.changes) throw new ApiError(409, "You have already started this event board.");
    const token = await sign(env, { use: "round", pid: player, rid, exp: now + DAY });
    return respond(
        {
            id: rid,
            style: "Word Cup",
            size: e.size,
            seed,
            board: deal(e.size, BigInt("0x" + seed)),
            started: now,
            durationMs: durationMs(e.size),
            boardKey: e.id,
            dictionaryHash,
            token,
        },
        201,
    );
}
