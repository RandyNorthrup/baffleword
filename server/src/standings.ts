// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { readCode } from "./board-code.ts";
import { ApiError, respond, type Env } from "./http.ts";
import { validSize } from "./rules.ts";
import type { Player } from "./accounts.ts";

export async function standings(url: URL, env: Env, player?: Player): Promise<Response> {
    const code = url.searchParams.get("code");
    const decoded = code ? readCode(code) : null;
    if (code && !decoded) throw new ApiError(400, "That board code does not check out.");
    const size = decoded?.size ?? Number(url.searchParams.get("size") ?? 4);
    const style = url.searchParams.get("style") ?? "tournament";
    const scope = url.searchParams.get("scope") ?? "global";
    const period = url.searchParams.get("period") ?? "all";
    if (
        !validSize(size) ||
        !["daily", "seeded", "tournament"].includes(style) ||
        !["global", "friends", "around"].includes(scope) ||
        !["all", "month", "week"].includes(period)
    )
        throw new ApiError(400, "Unknown standings table.");
    if (!player && scope !== "global") throw new ApiError(401, "Sign in for personal standings.");
    const today = new Date();
    const key =
        style === "tournament"
            ? ""
            : (decoded?.key ?? url.searchParams.get("key") ?? today.toISOString().slice(0, 10));
    if (style === "daily" && !/^\d{4}-\d{2}-\d{2}$/.test(key))
        throw new ApiError(400, "Choose a Daily date.");
    if (style === "seeded" && !/^(?:[nc]-)?[0-9a-f]{16}$/i.test(key))
        throw new ApiError(400, "Choose a board code.");
    let since = 0;
    if (period === "month") since = Date.UTC(today.getUTCFullYear(), today.getUTCMonth(), 1);
    if (period === "week")
        since = Date.UTC(
            today.getUTCFullYear(),
            today.getUTCMonth(),
            today.getUTCDate() - ((today.getUTCDay() + 6) % 7),
        );
    const user = player?.id ?? "";
    const table = await env.DB.prepare(
        `WITH scores AS (
    SELECT r.player,p.handle,r.points,r.word_count AS words,r.last_ms,r.finished,
      ROW_NUMBER() OVER(PARTITION BY r.player ORDER BY r.points DESC,r.last_ms,r.finished,r.id) AS personal
    FROM rounds r JOIN players p ON p.id=r.player
    WHERE r.event IS NULL AND r.style=? AND r.size=? AND r.board_key=? AND r.finished>=? AND r.review=0
      AND NOT EXISTS(SELECT 1 FROM blocks b WHERE (b.owner=? AND b.target=p.id) OR (b.owner=p.id AND b.target=?))
      AND (?<>'friends' OR p.id=? OR EXISTS(SELECT 1 FROM contacts c WHERE c.accepted=1
        AND c.first_id=MIN(?,p.id) AND c.second_id=MAX(?,p.id)))
  ), ranked AS (
    SELECT player,handle,points,words,last_ms AS lastMs,ROW_NUMBER() OVER(ORDER BY points DESC,last_ms,finished,player) AS rank
    FROM scores WHERE personal=1
  )
  SELECT * FROM ranked WHERE ?<>'around' OR rank BETWEEN
    (SELECT rank-5 FROM ranked WHERE player=?) AND (SELECT rank+5 FROM ranked WHERE player=?)
  ORDER BY rank LIMIT 100`,
    )
        .bind(style, size, key.toLowerCase(), since, user, user, scope, user, user, user, scope, user, user)
        .all();
    return respond({ style, size, period, scope, key, entries: table.results });
}
