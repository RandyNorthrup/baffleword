// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { ApiError, uuidv7, type Env } from "./http.ts";
import { deal, durationMs, scoreWord, spelling, validSize, type Size } from "./rules.ts";
import { startingRating, updateRating, type Rating } from "./rating.ts";
import { words } from "./rounds.ts";

interface Match {
    id: string;
    size: Size;
    format: "race" | "claim";
    a: string | null;
    b: string | null;
    seed: string;
    opens: number;
    ends: number;
    settlement: string | null;
    forfeit: string | null;
    a_seen: number | null;
    b_seen: number | null;
}
// The lobby polls every second, so a longer silence means the player has gone.
const PRESENCE_MS = 8_000;
const UNRATED = "unrated/";
const nowSeed = () => crypto.getRandomValues(new BigUint64Array(1))[0].toString(16).padStart(16, "0");
const tick = () => Date.now();

async function matchFor(env: Env, id: string, player: string): Promise<Match> {
    const row = await env.DB.prepare("SELECT * FROM matches WHERE id=? AND (a=? OR b=?)")
        .bind(id, player, player)
        .first<Match>();
    if (!row) throw new ApiError(404, "Match not found.");
    return row;
}

async function totals(env: Env, id: string): Promise<Map<string, number>> {
    const rows = await env.DB.prepare(
        "SELECT player,SUM(points) AS score FROM match_words WHERE match_id=? GROUP BY player",
    )
        .bind(id)
        .all<{ player: string; score: number }>();
    return new Map(rows.results.map((r) => [r.player, r.score]));
}

async function settle(env: Env, m: Match): Promise<void> {
    if (m.settlement || (tick() < m.ends && !m.forfeit && m.a && m.b)) return;
    // An opponent who never opened the board leaves the match unrated for both.
    const rated = m.a && m.b && m.a_seen !== null && m.b_seen !== null;
    const marker = (rated ? "" : UNRATED) + uuidv7();
    const update = env.DB.prepare("UPDATE matches SET settlement=? WHERE id=? AND settlement IS NULL").bind(
        marker,
        m.id,
    );
    if (!m.a || !m.b || !rated) {
        await update.run();
        m.settlement = marker;
        return;
    }
    const scores = await totals(env, m.id);
    const difference = (scores.get(m.a) ?? 0) - (scores.get(m.b) ?? 0);
    const result = m.forfeit ? (m.forfeit === m.a ? 0 : 1) : difference === 0 ? 0.5 : difference > 0 ? 1 : 0;
    const ratings = await env.DB.prepare(
        "SELECT player,value,deviation,volatility FROM ratings WHERE (player=? OR player=?) AND size=?",
    )
        .bind(m.a, m.b, m.size)
        .all<Rating & { player: string }>();
    const original = (id: string) => ratings.results.find((r) => r.player === id) ?? startingRating;
    const ra = original(m.a),
        rb = original(m.b);
    function store(player: string, r: Rating) {
        return env.DB.prepare(
            `INSERT INTO ratings(player,size,value,deviation,volatility,played)
      SELECT ?,?,?,?,?,1 WHERE EXISTS(SELECT 1 FROM matches WHERE id=? AND settlement=?)
      ON CONFLICT(player,size) DO UPDATE SET value=excluded.value,deviation=excluded.deviation,volatility=excluded.volatility,played=played+1`,
        ).bind(player, m.size, r.value, r.deviation, r.volatility, m.id, marker);
    }
    await env.DB.batch([
        update,
        store(m.a, updateRating(ra, [{ opponent: rb, score: result }])),
        store(m.b, updateRating(rb, [{ opponent: ra, score: 1 - result }])),
    ]);
    m.settlement = marker;
}

async function markSeen(env: Env, m: Match, player: string): Promise<void> {
    const seat = m.a === player ? "a_seen" : "b_seen";
    const now = tick();
    if (m[seat] !== null || now < m.opens || now >= m.ends || m.settlement || m.forfeit) return;
    m[seat] = now;
    await env.DB.prepare(`UPDATE matches SET ${seat}=? WHERE id=? AND ${seat} IS NULL`).bind(now, m.id).run();
}

export async function state(env: Env, id: string, player: string) {
    const m = await matchFor(env, id, player);
    await markSeen(env, m, player);
    await settle(env, m);
    const other = m.a === player ? m.b : m.a;
    const name = other
        ? await env.DB.prepare("SELECT handle FROM players WHERE id=?").bind(other).first<string>("handle")
        : null;
    const scores = await totals(env, id);
    const over = !!m.settlement || !!m.forfeit || tick() >= m.ends || !other;
    const live = tick() >= m.opens && !over;
    const claimed = await env.DB.prepare(
        "SELECT word,player FROM match_words WHERE match_id=? AND (player=? OR claimed IS NOT NULL) ORDER BY at_ms,word",
    )
        .bind(id, player)
        .all<{ word: string; player: string }>();
    const message = await env.DB.prepare(
        "SELECT phrase FROM messages m WHERE match_id=? AND recipient=? AND state='visible' AND NOT EXISTS(SELECT 1 FROM blocks WHERE (owner=m.recipient AND target=m.sender) OR (owner=m.sender AND target=m.recipient)) ORDER BY sent DESC,id DESC LIMIT 1",
    )
        .bind(id, player)
        .first<string>("phrase");
    return {
        id,
        size: m.size,
        format: m.format,
        message,
        opponent: name ?? "Former player",
        opens: m.opens,
        ends: m.ends,
        serverNow: tick(),
        state: over ? "finished" : live ? "playing" : "countdown",
        seed: live ? m.seed : null,
        board: live ? deal(m.size, BigInt("0x" + m.seed)) : null,
        score: scores.get(player) ?? 0,
        opponentScore: other ? (scores.get(other) ?? 0) : 0,
        forfeit: m.forfeit,
        unrated: over && (!m.settlement || m.settlement === "cancelled" || m.settlement.startsWith(UNRATED)),
        mine: claimed.results.filter((w) => w.player === player).map((w) => w.word),
        theirs: claimed.results.filter((w) => w.player !== player).map((w) => w.word),
    };
}

export async function findMatch(env: Env, player: string) {
    const current = await env.DB.prepare(
        "SELECT id FROM matches WHERE (a=? OR b=?) AND settlement IS NULL ORDER BY opens DESC LIMIT 1",
    )
        .bind(player, player)
        .first<string>("id");
    if (current) return state(env, current, player);
    const heartbeat = Date.now();
    await env.DB.prepare("UPDATE queue SET seen=? WHERE player=? AND seen>?")
        .bind(heartbeat, player, heartbeat - 120000)
        .run();
    const waiting = await env.DB.prepare("SELECT size,format FROM queue WHERE player=? AND seen>?")
        .bind(player, tick() - 120_000)
        .first<{ size: Size; format: string }>();
    return { state: waiting ? "waiting" : "idle", ...waiting };
}

export async function queue(env: Env, player: string, size: unknown, format: unknown) {
    if (!validSize(size) || (format !== "race" && format !== "claim"))
        throw new ApiError(400, "Choose Race or Claim and a board size.");
    const prior = await findMatch(env, player);
    if (prior.state === "countdown" || prior.state === "playing") return prior;
    const now = tick();
    await env.DB.prepare(
        `INSERT INTO queue(player,size,format,joined,seen) VALUES(?,?,?,?,?)
    ON CONFLICT(player) DO UPDATE SET size=excluded.size,format=excluded.format,seen=excluded.seen,
    joined=CASE WHEN size=excluded.size AND format=excluded.format AND joined>? THEN joined ELSE excluded.joined END`,
    )
        .bind(player, size, format, now, now, now - 120_000)
        .run();
    await pairWaiting(env, player, size, format, now);
    return findMatch(env, player);
}

// A search widens while both players wait. Polling may pair an existing search,
// but must never insert a player who has just canceled one.
export async function pollQueue(env: Env, player: string) {
    const current = await findMatch(env, player);
    if (current.state !== "waiting" || !validSize(current.size) || !current.format) return current;
    await pairWaiting(env, player, current.size, current.format, tick());
    return findMatch(env, player);
}

async function pairWaiting(env: Env, player: string, size: Size, format: string, now: number) {
    const opponent = await env.DB.prepare(
        `SELECT q.player FROM queue q LEFT JOIN ratings r ON r.player=q.player AND r.size=q.size
    WHERE q.player<>? AND q.size=? AND q.format=? AND q.seen>?
    AND NOT EXISTS(SELECT 1 FROM blocks WHERE (owner=? AND target=q.player) OR (owner=q.player AND target=?))
    AND ABS(COALESCE(r.value,1500)-COALESCE((SELECT value FROM ratings WHERE player=? AND size=?),1500))<200+(?-q.joined)/100
    ORDER BY q.joined,q.player LIMIT 1`,
    )
        .bind(player, size, format, now - PRESENCE_MS, player, player, player, size, now)
        .first<string>("player");
    if (opponent) {
        const id = uuidv7(),
            opens = now + 3000;
        await env.DB.batch([
            env.DB.prepare(
                `INSERT INTO matches(id,size,format,a,b,seed,opens,ends)
        SELECT ?,?,?,?,?,?,?,? WHERE (SELECT COUNT(*) FROM queue WHERE player IN (?,?) AND size=? AND format=?)=2
        AND NOT EXISTS(SELECT 1 FROM matches WHERE settlement IS NULL AND (a IN (?,?) OR b IN (?,?)))
        AND NOT EXISTS(SELECT 1 FROM blocks WHERE (owner=? AND target=?) OR (owner=? AND target=?))`,
            ).bind(
                id,
                size,
                format,
                player,
                opponent,
                nowSeed(),
                opens,
                opens + durationMs(size),
                player,
                opponent,
                size,
                format,
                player,
                opponent,
                player,
                opponent,
                player,
                opponent,
                opponent,
                player,
            ),
            env.DB.prepare(
                "DELETE FROM queue WHERE player IN (?,?) AND EXISTS(SELECT 1 FROM matches WHERE id=?)",
            ).bind(player, opponent, id),
        ]);
    }
}

export async function submitMatchWord(env: Env, id: string, player: string, path: unknown) {
    const m = await matchFor(env, id, player);
    await markSeen(env, m, player);
    const word = spelling(deal(m.size, BigInt("0x" + m.seed)), m.size, path);
    if (!word || !words.has(word) || !scoreWord(word, m.size))
        throw new ApiError(422, "That path does not spell a scoring word.");
    const now = tick();
    const accepted = await env.DB.prepare(
        `INSERT OR IGNORE INTO match_words(match_id,player,word,claimed,points,at_ms)
    SELECT ?,?,?,?,?,? WHERE EXISTS(SELECT 1 FROM matches WHERE id=? AND opens<=? AND ends>? AND settlement IS NULL AND forfeit IS NULL AND a IS NOT NULL AND b IS NOT NULL)`,
    )
        .bind(
            id,
            player,
            word,
            m.format === "claim" ? word : null,
            scoreWord(word, m.size),
            now,
            m.id,
            now,
            now,
        )
        .run();
    return { accepted: accepted.meta.changes === 1, word, match: await state(env, id, player) };
}

export async function concede(env: Env, id: string, player: string) {
    await markSeen(env, await matchFor(env, id, player), player);
    await env.DB.prepare(
        "UPDATE matches SET forfeit=? WHERE id=? AND ends>? AND forfeit IS NULL AND settlement IS NULL",
    )
        .bind(player, id, tick())
        .run();
    return state(env, id, player);
}
