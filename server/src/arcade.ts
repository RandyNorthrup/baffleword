// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { ApiError, digest, readBody, respond, sign, verify, uuidv7, type Env } from "./http.ts";
import { dailySeed } from "./rules.ts";
import { dictionaryHash } from "./rounds.ts";
import { judge, wakeJudge } from "./judge.ts";

export const arcadeRules = "arcade-replay-1";
const DAY = 86400000;
interface Run {
    id: string;
    player: string;
    kind: string;
    seed: string;
    week: string | null;
    started: number;
    finished: number | null;
    points: number;
    words: number;
    elapsed_ms: number;
    clears: number;
    review: number;
    replay_hash: string | null;
}
export function hasJudge(env: Env) {
    return !!(env.JUDGE_KEY && (judge(env) || env.JUDGE_URL));
}

export async function startArcade(request: Request, env: Env, player: string) {
    if (!hasJudge(env)) throw new ApiError(503, "Ranked Arcade verification is unavailable.");
    const data = await readBody(request, 1024);
    if (data.rules !== arcadeRules || data.dictionaryHash !== dictionaryHash)
        throw new ApiError(409, "Update the game for ranked Arcade.");
    if (data.kind !== "weekly" && data.kind !== "endless") throw new ApiError(400, "Choose Weekly or Endless.");
    const now = Date.now(),
        day = new Date(now);
    const monday = new Date(
        Date.UTC(day.getUTCFullYear(), day.getUTCMonth(), day.getUTCDate() - ((day.getUTCDay() + 6) % 7)),
    )
        .toISOString()
        .slice(0, 10);
    const week = data.kind === "weekly" ? monday : null;
    const seed = (week ? await dailySeed(week, 5) : crypto.getRandomValues(new BigUint64Array(1))[0])
        .toString(16)
        .padStart(16, "0");
    const id = uuidv7();
    await env.DB.prepare("INSERT INTO arcade_runs(id,player,kind,seed,week,started) VALUES(?,?,?,?,?,?)")
        .bind(id, player, data.kind, seed, week, now)
        .run();
    await wakeJudge(env);
    const token = await sign(env, { use: "arcade", pid: player, rid: id, exp: now + DAY * 2 });
    return respond({ id, kind: data.kind, seed, week, started: now, rules: arcadeRules, token }, 201);
}

export async function arcadeInput(request: Request, env: Env, player: string, id: string, part: string) {
    const body = await readBody(request, 180000);
    const token = typeof body.token === "string" ? await verify(env, body.token, "arcade") : null;
    if (token?.pid !== player || token.rid !== id)
        throw new ApiError(403, "This Arcade ticket does not match.");
    const run = await env.DB.prepare("SELECT * FROM arcade_runs WHERE id=? AND player=?")
        .bind(id, player)
        .first<Run>();
    if (!run) throw new ApiError(404, "Arcade run not found.");
    const wallMs = Math.max(0, Date.now() - run.started) + 2000;
    if (part !== "finish") {
        const index = Number(part);
        if (!Number.isSafeInteger(index) || index < 0 || index >= 96 || index > 1 + wallMs / 128000)
            throw new ApiError(422, "Invalid recording part.");
        if (
            typeof body.content !== "string" ||
            body.content.length > 174764 ||
            body.content.length % 4 ||
            !/^[A-Za-z0-9+/]*={0,2}$/.test(body.content)
        )
            throw new ApiError(422, "Invalid recording data.");
        const hash = await digest(body.content);
        await env.DB.prepare(
            `INSERT OR IGNORE INTO arcade_chunks(run,part,content,digest,expires) SELECT ?,?,?,?,?
      WHERE EXISTS(SELECT 1 FROM arcade_runs WHERE id=? AND finished IS NULL)`,
        )
            .bind(id, index, body.content, hash, Date.now() + 30 * DAY, id)
            .run();
        if (
            (await env.DB.prepare("SELECT digest FROM arcade_chunks WHERE run=? AND part=?")
                .bind(id, index)
                .first<string>("digest")) !== hash
        )
            throw new ApiError(409, "A different recording part was already received.");
        await wakeJudge(env);
        return respond({ received: true });
    }
    const receipt = (r: Run) =>
        respond({ points: r.points, words: r.words, underReview: !!r.review, clears: r.clears });
    if (run.finished !== null) return receipt(run);
    const chunks = await env.DB.prepare(
        "SELECT part,content,digest FROM arcade_chunks WHERE run=? ORDER BY part",
    )
        .bind(id)
        .all<{ part: number; content: string; digest: string }>();
    if (
        !Number.isInteger(body.parts) ||
        body.parts !== chunks.results.length ||
        !chunks.results.length ||
        chunks.results.some((p, i) => p.part !== i)
    )
        throw new ApiError(422, "The recording is incomplete.");
    const payload = JSON.stringify({
        action: "verify",
        rules: arcadeRules,
        seed: run.seed,
        week: run.week,
        wallMs,
        chunks: chunks.results.map((c) => c.content),
    });
    const init = {
        method: "POST",
        headers: { "content-type": "application/json", authorization: env.JUDGE_KEY! },
        body: payload,
    };
    const verifier = judge(env);
    let audit: Response;
    try {
        audit = verifier
            ? await verifier.fetch("https://arcade.internal/replay", init)
            : await fetch(new URL("replay", env.JUDGE_URL!), {
                  ...init,
                  redirect: "manual",
                  signal: AbortSignal.timeout(60000),
              });
    } catch (error) {
        const message =
            error instanceof Error
                ? error.message.replaceAll(env.JUDGE_KEY!, "[private]").slice(0, 180)
                : "Unavailable";
        console.error("Private Arcade verifier connection", message);
        throw new ApiError(503, "The private Arcade verifier could not be reached.");
    }
    if (!audit.ok)
        throw new ApiError(
            audit.status === 422 ? 422 : 503,
            audit.status === 422
                ? "The recording did not reproduce a finished run."
                : "Arcade verification is temporarily unavailable.",
        );
    const result = (await audit.json()) as { points: number; words: number; elapsedMs: number; clears: number };
    if (
        ![result.points, result.words, result.elapsedMs, result.clears].every(
            (v) => Number.isSafeInteger(v) && v >= 0,
        ) ||
        result.elapsedMs > wallMs
    )
        throw new ApiError(503, "The verifier did not return a usable result.");
    const review = result.words >= 15 && result.words * 800 > result.elapsedMs;
    const hash = await digest(chunks.results.map((c) => c.digest).join("."));
    await env.DB.prepare(
        "UPDATE arcade_runs SET finished=?,points=?,words=?,elapsed_ms=?,clears=?,review=?,replay_hash=? WHERE id=? AND finished IS NULL",
    )
        .bind(
            Date.now(),
            result.points,
            result.words,
            result.elapsedMs,
            result.clears,
            Number(review),
            hash,
            id,
        )
        .run();
    const saved = await env.DB.prepare("SELECT * FROM arcade_runs WHERE id=?").bind(id).first<Run>();
    if (!saved || saved.replay_hash !== hash)
        throw new ApiError(409, "The run was already submitted with another recording.");
    return receipt(saved);
}

export async function arcadeRanks(url: URL, env: Env, player?: string) {
    const kind = url.searchParams.get("kind") ?? "endless",
        scope = url.searchParams.get("scope") ?? "global";
    if (!["endless", "weekly"].includes(kind) || !["global", "around", "friends"].includes(scope))
        throw new ApiError(400, "Unknown Arcade table.");
    if (!player && scope !== "global") throw new ApiError(401, "Sign in for personal standings.");
    const today = new Date();
    const monday = new Date(
        Date.UTC(
            today.getUTCFullYear(),
            today.getUTCMonth(),
            today.getUTCDate() - ((today.getUTCDay() + 6) % 7),
        ),
    )
        .toISOString()
        .slice(0, 10);
    const week = url.searchParams.get("week") ?? monday;
    if (!/^\d{4}-\d{2}-\d{2}$/.test(week)) throw new ApiError(400, "Choose an event week.");
    const me = player ?? "";
    const period = url.searchParams.get("period") ?? "all";
    if (!["all", "week", "month"].includes(period)) throw new ApiError(400, "Choose a standings period.");
    const since =
        period === "week"
            ? Date.parse(monday + "T00:00:00Z")
            : period === "month"
              ? Date.UTC(today.getUTCFullYear(), today.getUTCMonth(), 1)
              : 0;
    const rows = await env.DB.prepare(
        `WITH scores AS(SELECT a.player,p.handle,a.points,a.words,a.elapsed_ms,a.finished,
    ROW_NUMBER() OVER(PARTITION BY a.player ORDER BY points DESC,elapsed_ms,finished,a.id) AS personal
    FROM arcade_runs a JOIN players p ON p.id=a.player
    WHERE a.kind=? AND a.finished>=? AND review=0 AND (?<>'weekly' OR a.week=?)
    AND NOT EXISTS(SELECT 1 FROM blocks WHERE (owner=? AND target=p.id) OR (target=? AND owner=p.id))
    AND (?<>'friends' OR p.id=? OR EXISTS(SELECT 1 FROM contacts WHERE accepted=1 AND first_id=MIN(?,p.id) AND second_id=MAX(?,p.id)))),
    ranked AS(SELECT player,handle,points,words,ROW_NUMBER() OVER(ORDER BY points DESC,elapsed_ms,finished,player) AS rank FROM scores WHERE personal=1)
    SELECT * FROM ranked WHERE ?<>'around' OR rank BETWEEN (SELECT rank-5 FROM ranked WHERE player=?) AND (SELECT rank+5 FROM ranked WHERE player=?) ORDER BY rank LIMIT 100`,
    )
        .bind(kind, since, kind, week, me, me, scope, me, me, me, scope, me, me)
        .all();
    return respond({ entries: rows.results, week });
}
