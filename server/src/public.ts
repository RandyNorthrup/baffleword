// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { ApiError, respond, type Env } from "./http.ts";
import { handleKeys } from "./handles.ts";
import { validSize } from "./rules.ts";

export async function publicProfile(env: Env, handle: string) {
    const key = handleKeys(handle);
    const player = await env.DB.prepare("SELECT id,handle FROM players WHERE folded=?")
        .bind(key.folded)
        .first<{ id: string; handle: string }>();
    if (!player) throw new ApiError(404, "Player not found.");
    const ratings = await env.DB.prepare(
        "SELECT size,ROUND(value) AS rating,played FROM ratings WHERE player=? ORDER BY size",
    )
        .bind(player.id)
        .all();
    const scores = await env.DB.prepare(
        "SELECT style,size,points,word_count AS words,finished FROM rounds WHERE player=? AND finished IS NOT NULL AND review=0 ORDER BY finished DESC LIMIT 12",
    )
        .bind(player.id)
        .all();
    return respond({ handle: player.handle, ratings: ratings.results, scores: scores.results });
}

export async function streaks(url: URL, env: Env, owner?: string) {
    const size = Number(url.searchParams.get("size") ?? 4),
        scope = url.searchParams.get("scope") ?? "global";
    if (!validSize(size) || !["global", "friends", "around"].includes(scope))
        throw new ApiError(400, "Choose a board and standings audience.");
    if (scope !== "global" && !owner) throw new ApiError(401, "Sign in for personal standings.");
    const me = owner ?? "",
        yesterday = new Date(Date.now() - 86400000).toISOString().slice(0, 10);
    const rows = await env.DB.prepare(
        `WITH days AS (
    SELECT r.player,r.daily,p.handle,julianday(r.daily)-ROW_NUMBER() OVER(PARTITION BY r.player ORDER BY r.daily) AS series
    FROM rounds r JOIN players p ON p.id=r.player WHERE r.size=? AND r.style='daily' AND r.finished IS NOT NULL AND r.review=0
    AND NOT EXISTS(SELECT 1 FROM blocks WHERE (owner=? AND target=p.id) OR (target=? AND owner=p.id))
    AND (?<>'friends' OR p.id=? OR EXISTS(SELECT 1 FROM contacts WHERE accepted=1 AND first_id=MIN(?,p.id) AND second_id=MAX(?,p.id)))
  ), counts AS (SELECT player,handle,count(*) AS points,MAX(daily) AS latest FROM days GROUP BY player,handle,series HAVING MAX(daily)>=?),
  ranked AS (SELECT player,handle,points,0 AS words,'days' AS unit,ROW_NUMBER() OVER(ORDER BY points DESC,latest DESC,player) AS rank FROM counts)
  SELECT * FROM ranked WHERE ?<>'around' OR rank BETWEEN (SELECT rank-5 FROM ranked WHERE player=?) AND (SELECT rank+5 FROM ranked WHERE player=?) ORDER BY rank LIMIT 100`,
    )
        .bind(size, me, me, scope, me, me, me, yesterday, scope, me, me)
        .all();
    return respond({ entries: rows.results });
}

export async function cachedTable(request: Request, env: Env, read: () => Promise<Response>) {
    if (request.headers.has("authorization") || typeof caches === "undefined") return read();
    const url = new URL(request.url);
    const version = await env.DB.prepare("SELECT version FROM ranks_revision WHERE id=1").first<number>(
        "version",
    );
    url.searchParams.set("revision", String(version));
    const key = new Request(url, { method: "GET" });
    const cache = caches.default;
    const hit = await cache.match(key);
    if (hit) return hit;
    const fresh = await read();
    if (!fresh.ok) return fresh;
    const result = new Response(fresh.body, fresh);
    result.headers.set("cache-control", "public, max-age=30");
    await cache.put(key, result.clone());
    return result;
}
