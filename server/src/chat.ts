// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { ApiError, randomToken, readBody, respond, uuidv7, digest, type Env } from "./http.ts";
import { handleKeys } from "./handles.ts";
import moderation from "./moderation.json";

export const phrases = [
    "Good luck!",
    "Nice word!",
    "Well played!",
    "Hello!",
    "Thanks!",
    "Great game!",
] as const;
const flagged = new Set([...moderation.strong, ...moderation.exact].map((w) => w.toLowerCase()));
const patterns = moderation.patterns.map((p) => new RegExp(p, "iu"));

async function connection(env: Env, owner: string, handle: unknown, match?: string | null) {
    const target = await env.DB.prepare("SELECT id FROM players WHERE folded=?")
        .bind(handleKeys(handle).folded)
        .first<string>("id");
    if (!target || target === owner) throw new ApiError(404, "Player not available.");
    const [first, second] = [owner, target].sort();
    const blocked = await env.DB.prepare(
        "SELECT 1 FROM blocks WHERE (owner=? AND target=?) OR (owner=? AND target=?)",
    )
        .bind(owner, target, target, owner)
        .first();
    if (blocked) throw new ApiError(404, "Player not available.");
    const friend = !!(await env.DB.prepare(
        "SELECT 1 FROM contacts WHERE first_id=? AND second_id=? AND accepted=1",
    )
        .bind(first, second)
        .first());
    const opponents = match
        ? !!(await env.DB.prepare("SELECT 1 FROM matches WHERE id=? AND a IN (?,?) AND b IN (?,?) AND ends>?")
              .bind(match, owner, target, owner, target, Date.now() - 120_000)
              .first())
        : false;
    if (!friend && !opponents)
        throw new ApiError(403, "Chat is available between friends or current opponents.");
    return { target, friend, first, second };
}

export async function chat(request: Request, env: Env, owner: string) {
    const url = new URL(request.url);
    if (request.method === "GET") {
        const { target } = await connection(
            env,
            owner,
            url.searchParams.get("handle"),
            url.searchParams.get("match"),
        );
        const rows = await env.DB.prepare(
            `SELECT id,sender,recipient,phrase,content,state,sent FROM
      (SELECT * FROM messages WHERE ((sender=? AND recipient=?) OR (sender=? AND recipient=? AND state='visible'))
      AND sent>? ORDER BY sent DESC,id DESC LIMIT 60) ORDER BY sent,id`,
        )
            .bind(owner, target, target, owner, Date.now() - 30 * 86400000)
            .all();
        return respond({ messages: rows.results });
    }
    const data = await readBody(request, 2048);
    const match = typeof data.match === "string" ? data.match : null;
    const { target, friend, first, second } = await connection(env, owner, data.handle, match);
    let content: string | null = null,
        phrase: string | null = null,
        status = "visible";
    if (typeof data.phrase === "string" && phrases.some((p) => p === data.phrase)) phrase = data.phrase;
    else if (typeof data.content === "string" && friend) {
        content = data.content.trim().normalize("NFKC");
        if (!content || [...content].length > 240 || /[\p{Cc}\p{Cf}]/u.test(content))
            throw new ApiError(400, "Use up to 240 visible characters.");
        if (!env.MODERATION_SECRET || env.MODERATION_SECRET.length < 32)
            throw new ApiError(503, "Friend text is unavailable. Use a quick message instead.");
        if (
            (await env.DB.prepare("SELECT count(*) AS n FROM players WHERE id IN (?,?) AND allow_friend_text=1")
                .bind(owner, target)
                .first<number>("n")) !== 2
        )
            throw new ApiError(403, "Both friends must enable text chat in Account.");
        const tokens = content.toLowerCase().split(/[^\p{L}\p{Nd}]+/u);
        if (tokens.some((w) => flagged.has(w) || patterns.some((p) => p.test(w)))) status = "pending";
    } else throw new ApiError(400, "Choose a quick message.");
    const id = uuidv7();
    const saved = await env.DB.prepare(
        `INSERT INTO messages(id,sender,recipient,match_id,phrase,content,state,sent)
    SELECT ?,?,?,?,?,?,?,? WHERE NOT EXISTS(SELECT 1 FROM blocks WHERE (owner=? AND target=?) OR (owner=? AND target=?))
    AND (EXISTS(SELECT 1 FROM contacts WHERE first_id=? AND second_id=? AND accepted=1)
    OR (? IS NULL AND EXISTS(SELECT 1 FROM matches WHERE id=? AND a IN (?,?) AND b IN (?,?) AND ends>?)))
    AND (? IS NULL OR (SELECT COUNT(*) FROM players WHERE id IN (?,?) AND allow_friend_text=1)=2)`,
    )
        .bind(
            id,
            owner,
            target,
            match,
            phrase,
            content,
            status,
            Date.now(),
            owner,
            target,
            target,
            owner,
            first,
            second,
            content,
            match,
            owner,
            target,
            owner,
            target,
            Date.now() - 120_000,
            content,
            owner,
            target,
        )
        .run();
    if (!saved.meta.changes) throw new ApiError(403, "The conversation is no longer available.");
    if (match && env.ROOMS) {
        const stub = env.ROOMS.get(env.ROOMS.idFromName(match));
        await stub.fetch("https://room.internal/notify", {
            headers: { "X-Game-Player": owner, "X-Game-Match": match },
        });
    }
    return respond({ id, state: status }, 201);
}

export async function preferences(request: Request, env: Env, owner: string) {
    const body = await readBody(request, 1024);
    const enabled = body.allowFriendText === true;
    if (enabled && body.ageConfirmed !== true)
        throw new ApiError(400, "Confirm that you are at least 13 to enable friends-only text.");
    await env.DB.prepare("UPDATE players SET allow_friend_text=? WHERE id=?")
        .bind(Number(enabled), owner)
        .run();
    return respond({ allowFriendText: enabled });
}

// Scores of a suspended profile wait under their own mark, so restoring it returns exactly what it hid.
const HIDDEN = 3;

/** Clears an offensive handle, or suspends and restores a profile, by player id. */
async function moderatePlayer(env: Env, id: string, decision: unknown) {
    const player = await env.DB.prepare("SELECT folded,skeleton FROM players WHERE id=?")
        .bind(id)
        .first<{ folded: string; skeleton: string }>();
    if (!player) throw new ApiError(404, "Player not found.");
    if (decision === "rename") {
        const name = "Player_" + randomToken().replace(/[^A-Za-z0-9]/g, "").slice(0, 8);
        const keys = handleKeys(name);
        await env.DB.batch([
            env.DB.prepare(
                "UPDATE players SET handle=?,folded=?,skeleton=?,renamed=NULL WHERE id=?",
            ).bind(keys.handle, keys.folded, keys.skeleton, id),
            env.DB.prepare("INSERT OR REPLACE INTO held_handles(folded,skeleton,until_ms) VALUES(?,?,?)").bind(
                player.folded,
                player.skeleton,
                Date.now() + 3650 * 86400000,
            ),
        ]);
    } else if (decision === "suspend" || decision === "restore") {
        const [from, to] = decision === "suspend" ? [0, HIDDEN] : [HIDDEN, 0];
        await env.DB.batch([
            env.DB.prepare("UPDATE players SET suspended=? WHERE id=?").bind(
                decision === "suspend" ? Date.now() : null,
                id,
            ),
            env.DB.prepare("DELETE FROM sessions WHERE player=?").bind(id),
            env.DB.prepare("DELETE FROM queue WHERE player=?").bind(id),
            env.DB.prepare(
                "UPDATE rounds SET review=? WHERE player=? AND review=? AND finished IS NOT NULL",
            ).bind(to, id, from),
            env.DB.prepare(
                "UPDATE arcade_runs SET review=? WHERE player=? AND review=? AND finished IS NOT NULL",
            ).bind(to, id, from),
        ]);
    } else throw new ApiError(400, "Unknown moderation decision.");
}

export async function moderate(request: Request, env: Env) {
    const supplied = request.headers.get("authorization")?.slice(7) ?? "";
    if (
        !env.MODERATION_SECRET ||
        env.MODERATION_SECRET.length < 32 ||
        (await digest(supplied)) !== (await digest(env.MODERATION_SECRET))
    )
        throw new ApiError(403, "Moderator access required.");
    if (request.method === "GET") {
        const messages = await env.DB.prepare(
            "SELECT id,sender,content,sent FROM messages WHERE state='pending' ORDER BY sent LIMIT 100",
        ).all();
        const scores = await env.DB.prepare(
            "SELECT id,player,points,word_count,finished FROM rounds WHERE review=1 ORDER BY finished LIMIT 100",
        ).all();
        const reports = await env.DB.prepare(
            "SELECT r.*,p.handle,p.suspended FROM reports r LEFT JOIN players p ON p.id=r.subject ORDER BY r.created LIMIT 100",
        ).all();
        const arcade = await env.DB.prepare(
            "SELECT id,player,kind,points,words,finished FROM arcade_runs WHERE review=1 ORDER BY finished LIMIT 100",
        ).all();
        return respond({
            messages: messages.results,
            scores: scores.results,
            arcade: arcade.results,
            reports: reports.results,
        });
    }
    const action = await readBody(request, 1024);
    const id = typeof action.id === "string" ? action.id : "";
    if (action.kind === "message" && (action.decision === "approve" || action.decision === "reject")) {
        await env.DB.prepare("UPDATE messages SET state=? WHERE id=? AND state='pending'")
            .bind(action.decision === "approve" ? "visible" : "rejected", id)
            .run();
    } else if (action.kind === "score" && (action.decision === "approve" || action.decision === "reject")) {
        await env.DB.prepare("UPDATE rounds SET review=? WHERE id=? AND review=1")
            .bind(action.decision === "approve" ? 0 : 2, id)
            .run();
    } else if (action.kind === "arcade" && (action.decision === "approve" || action.decision === "reject")) {
        await env.DB.prepare("UPDATE arcade_runs SET review=? WHERE id=? AND review=1")
            .bind(action.decision === "approve" ? 0 : 2, id)
            .run();
    } else if (action.kind === "report" && action.decision === "resolved") {
        await env.DB.prepare("DELETE FROM reports WHERE id=?").bind(id).run();
    } else if (action.kind === "player") {
        await moderatePlayer(env, id, action.decision);
    } else throw new ApiError(400, "Unknown moderation decision.");
    return respond({ reviewed: true });
}
