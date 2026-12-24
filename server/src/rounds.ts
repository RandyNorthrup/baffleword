// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import dictionary from "../../src/Baffleword.App/Assets/WordLists/english.txt";
import { ApiError, digest, rankedSeed, readBody, respond, sign, verify, uuidv7, type Env } from "./http.ts";
import { deal, durationMs, reviewRound, validSize, type RankedStyle, type Size } from "./rules.ts";
import type { Player } from "./accounts.ts";

export const dictionaryHash = "ae53fdba5afda20aa6425ba91bd0d0f35549b4c318ae4edc0a0dd9b0c5108e66";
export const words = new Set(dictionary.trim().toUpperCase().split(/\s+/));
const DAY = 86_400_000;
const DELIVERY_MS = 45_000;
interface StoredRound {
    id: string;
    player: string;
    style: RankedStyle;
    size: Size;
    seed: string;
    started: number;
    finished: number | null;
    points: number;
    word_count: number;
    review: number;
    submission_hash: string | null;
}

export async function startRound(request: Request, env: Env, player: Player): Promise<Response> {
    const body = await readBody(request, 2048);
    if (!validSize(body.size) || !["tournament", "daily", "seeded"].includes(String(body.style)))
        throw new ApiError(400, "Choose a board and a ranked game.");
    const style = body.style as RankedStyle;
    const size = body.size;
    if (body.dictionaryHash !== dictionaryHash)
        throw new ApiError(409, "Update the game to use the current ranked dictionary.");
    const now = Date.now();
    const day = new Date(now).toISOString().slice(0, 10);
    let seed = crypto.getRandomValues(new BigUint64Array(1))[0];
    // The offline Daily's results list every word, so the ranked Daily deals its own board.
    if (style === "daily") seed = await rankedSeed(env, "daily/" + day, size);
    if (style === "seeded") {
        if (typeof body.seed !== "string" || !/^[0-9a-f]{16}$/i.test(body.seed))
            throw new ApiError(400, "Enter a valid board code.");
        seed = BigInt("0x" + body.seed);
    }
    const hex = seed.toString(16).padStart(16, "0");
    const variant = style === "seeded" ? (body.variant ?? "letters") : "letters";
    if (variant !== "letters" && variant !== "numbers" && variant !== "cipher")
        throw new ApiError(400, "Unknown display variant.");
    const seededKey = variant === "letters" ? hex : (variant === "numbers" ? "n-" : "c-") + hex;
    const boardKey = style === "daily" ? day : style === "seeded" ? seededKey : "";
    const id = uuidv7();
    const saved = await env.DB.prepare(
        "INSERT OR IGNORE INTO rounds(id,player,style,size,seed,board_key,daily,started) VALUES(?,?,?,?,?,?,?,?)",
    )
        .bind(id, player.id, style, size, hex, boardKey, style === "daily" ? day : null, now)
        .run();
    if (!saved.meta.changes) throw new ApiError(409, "You already started today's ranked board.");
    const token = await sign(env, { use: "round", pid: player.id, rid: id, exp: now + DAY });
    return respond(
        {
            id,
            style,
            size,
            seed: hex,
            board: deal(size, seed),
            started: now,
            durationMs: durationMs(size),
            boardKey,
            dictionaryHash,
            variant,
            token,
        },
        201,
    );
}

export async function finishRound(request: Request, env: Env, player: Player, id: string): Promise<Response> {
    const body = await readBody(request);
    if (typeof body.token !== "string") throw new ApiError(403, "A ranked round token is required.");
    const token = await verify(env, body.token, "round");
    if (token.pid !== player.id || token.rid !== id)
        throw new ApiError(403, "This is another player's round.");
    const round = await env.DB.prepare("SELECT * FROM rounds WHERE id=? AND player=?")
        .bind(id, player.id)
        .first<StoredRound>();
    if (!round) throw new ApiError(404, "Round not found.");
    const submission = await digest(JSON.stringify(body.traces) ?? "");
    const reply = (row: StoredRound) =>
        respond({ points: row.points, words: row.word_count, underReview: Boolean(row.review) });
    if (round.finished !== null) {
        if (round.submission_hash !== submission)
            throw new ApiError(409, "This ranked round has already been recorded.");
        return reply(round);
    }
    const now = Date.now();
    if (now - round.started > durationMs(round.size) + DELIVERY_MS)
        throw new ApiError(409, "The ranked submission window has closed.");
    const result = reviewRound(
        deal(round.size, BigInt("0x" + round.seed)),
        round.size,
        body.traces,
        now - round.started + 1500,
        words,
    );
    if (!result) throw new ApiError(422, "The submitted traces do not match this board.");
    await env.DB.batch([
        env.DB.prepare(
            "UPDATE rounds SET finished=?,points=?,word_count=?,last_ms=?,review=?,submission_hash=? WHERE id=? AND finished IS NULL",
        ).bind(now, result.points, result.words, result.lastMs, Number(result.review), submission, id),
        env.DB.prepare(
            "INSERT OR IGNORE INTO round_replays(round_id,traces,expire_at) SELECT ?,?,? WHERE EXISTS(SELECT 1 FROM rounds WHERE id=? AND submission_hash=?)",
        ).bind(id, JSON.stringify(body.traces), now + 30 * DAY, id, submission),
    ]);
    const stored = await env.DB.prepare("SELECT * FROM rounds WHERE id=?").bind(id).first<StoredRound>();
    if (!stored || stored.submission_hash !== submission)
        throw new ApiError(409, "Another submission already completed this round.");
    return reply(stored);
}
