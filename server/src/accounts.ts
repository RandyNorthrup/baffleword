// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { ApiError, digest, randomToken, readBody, respond, sign, uuidv7, verify, type Env } from "./http.ts";
import { newHandleKeys } from "./handles.ts";

export const CONSENT = "online-2026-11";
const DAY = 86_400_000;
const ACCESS_MS = 15 * 60_000;
const REFRESH_MS = 30 * DAY;

const SUSPENDED = "This online profile is suspended. Write to support@baffleword.com for help.";

export interface Player {
    id: string;
    handle: string;
}
interface Account extends Player {
    folded: string;
    skeleton: string;
    renamed: number | null;
}

export async function signedIn(request: Request, env: Env): Promise<Player & { session: string }> {
    const auth = request.headers.get("authorization");
    if (!auth?.startsWith("Bearer ")) throw new ApiError(401, "Sign in to online play.");
    const payload = await verify(env, auth.slice(7), "player");
    const player = await env.DB.prepare(
        "SELECT p.id,p.handle,p.suspended,s.id AS session FROM sessions s JOIN players p ON p.id=s.player WHERE s.id=? AND s.player=? AND s.expires>?",
    )
        .bind(payload.sid, payload.pid, Date.now())
        .first<Player & { session: string; suspended: number | null }>();
    if (!player) throw new ApiError(401, "Sign in again.");
    if (player.suspended) throw new ApiError(403, SUSPENDED);
    await env.DB.prepare("UPDATE players SET last_seen=? WHERE id=? AND last_seen<?")
        .bind(Date.now(), player.id, Date.now() - 60_000)
        .run();
    return player;
}

async function tokens(env: Env, player: Player, session: string, refresh: string) {
    const expires = Date.now() + ACCESS_MS;
    return {
        player,
        access: await sign(env, { use: "player", pid: player.id, sid: session, exp: expires }),
        expires,
        refresh,
    };
}

export async function device(request: Request, env: Env): Promise<Response> {
    const body = await readBody(request, 2048);
    if (body.consent !== CONSENT) throw new ApiError(400, "Review and accept the online play notice.");
    if (typeof body.deviceProof !== "string" || !/^[A-Za-z0-9_-]{43}$/.test(body.deviceProof))
        throw new ApiError(400, "A device credential is required.");
    const deviceHash = await digest("device:" + body.deviceProof);
    const now = Date.now();
    let player = await env.DB.prepare(
        "SELECT id,handle FROM players WHERE device_hash=?1 OR id=(SELECT player FROM devices WHERE proof_hash=?1)",
    )
        .bind(deviceHash)
        .first<Player>();
    if (!player) {
        const keys = newHandleKeys(body.handle);
        const id = uuidv7();
        const result = await env.DB.prepare(
            `INSERT OR IGNORE INTO players(id,handle,folded,skeleton,device_hash,created,consent,last_seen)
      SELECT ?,?,?,?,?,?,?,? WHERE NOT EXISTS (SELECT 1 FROM held_handles WHERE until_ms>? AND (folded=? OR skeleton=?))`,
        )
            .bind(
                id,
                keys.handle,
                keys.folded,
                keys.skeleton,
                deviceHash,
                now,
                CONSENT,
                now,
                now,
                keys.folded,
                keys.skeleton,
            )
            .run();
        player = result.meta.changes
            ? { id, handle: keys.handle }
            : await env.DB.prepare(
                  "SELECT id,handle FROM players WHERE device_hash=?1 OR id=(SELECT player FROM devices WHERE proof_hash=?1)",
              )
                  .bind(deviceHash)
                  .first<Player>();
        if (!player) throw new ApiError(409, "That handle is already taken.");
    }
    return respond(await createSession(env, player), 201);
}

export async function createSession(env: Env, player: Player) {
    if (await env.DB.prepare("SELECT 1 FROM players WHERE id=? AND suspended IS NOT NULL").bind(player.id).first())
        throw new ApiError(403, SUSPENDED);
    const session = uuidv7();
    const refresh = randomToken();
    await env.DB.prepare("INSERT INTO sessions(id,player,refresh_hash,expires) VALUES(?,?,?,?)")
        .bind(session, player.id, await digest("refresh:" + refresh), Date.now() + REFRESH_MS)
        .run();
    return tokens(env, player, session, refresh);
}

export async function refresh(request: Request, env: Env): Promise<Response> {
    const body = await readBody(request, 1024);
    if (typeof body.refresh !== "string" || body.refresh.length !== 43)
        throw new ApiError(401, "Sign in again.");
    const old = await digest("refresh:" + body.refresh);
    const now = Date.now();
    const row = await env.DB.prepare(
        "SELECT p.id,p.handle,s.id AS session FROM sessions s JOIN players p ON p.id=s.player WHERE refresh_hash=? AND expires>?",
    )
        .bind(old, now)
        .first<Player & { session: string }>();
    if (!row) {
        // A token that was already exchanged is a copy: whoever holds the current one has to sign in again.
        await env.DB.prepare("DELETE FROM sessions WHERE previous_hash=?").bind(old).run();
        throw new ApiError(401, "Sign in again.");
    }
    const next = randomToken();
    const result = await env.DB.prepare(
        "UPDATE sessions SET refresh_hash=?,previous_hash=?,expires=? WHERE id=? AND refresh_hash=? AND expires>?",
    )
        .bind(await digest("refresh:" + next), old, now + REFRESH_MS, row.session, old, now)
        .run();
    if (result.meta.changes !== 1) throw new ApiError(401, "Sign in again.");
    return respond(await tokens(env, { id: row.id, handle: row.handle }, row.session, next));
}

/** Replaces the device recovery key. Every other device and session of this profile is signed out. */
export async function replaceDeviceKey(
    request: Request,
    env: Env,
    player: Player & { session: string },
): Promise<Response> {
    const body = await readBody(request, 1024);
    if (typeof body.deviceProof !== "string" || !/^[A-Za-z0-9_-]{43}$/.test(body.deviceProof))
        throw new ApiError(400, "A device credential is required.");
    const proof = await digest("device:" + body.deviceProof);
    const [changed] = await env.DB.batch([
        env.DB.prepare(
            "UPDATE OR IGNORE players SET device_hash=? WHERE id=? AND NOT EXISTS(SELECT 1 FROM devices WHERE proof_hash=? AND player<>?)",
        ).bind(proof, player.id, proof, player.id),
        env.DB.prepare(
            "DELETE FROM devices WHERE player=? AND EXISTS(SELECT 1 FROM players WHERE id=? AND device_hash=?)",
        ).bind(player.id, player.id, proof),
        env.DB.prepare(
            "DELETE FROM sessions WHERE player=? AND id<>? AND EXISTS(SELECT 1 FROM players WHERE id=? AND device_hash=?)",
        ).bind(player.id, player.session, player.id, proof),
    ]);
    if (!changed.meta.changes) throw new ApiError(409, "The recovery key could not be replaced. Try again.");
    return respond({ replaced: true });
}

export async function rename(request: Request, env: Env, id: string): Promise<Response> {
    const keys = newHandleKeys((await readBody(request, 1024)).handle);
    const now = Date.now();
    const old = await env.DB.prepare("SELECT id,handle,folded,skeleton,renamed FROM players WHERE id=?")
        .bind(id)
        .first<Account>();
    if (!old) throw new ApiError(404, "Player not found.");
    if (old.handle === keys.handle) return respond({ id, handle: old.handle });
    if (old.renamed && now - old.renamed < 30 * DAY)
        throw new ApiError(409, "Handles can change once every 30 days.");
    const changed = await env.DB.batch([
        env.DB.prepare("DELETE FROM held_handles WHERE until_ms<=?").bind(now),
        env.DB.prepare(
            `UPDATE OR IGNORE players SET handle=?,folded=?,skeleton=?,renamed=? WHERE id=? AND handle=?
      AND (renamed IS NULL OR renamed<=?) AND NOT EXISTS(SELECT 1 FROM held_handles WHERE folded=? OR skeleton=?)`,
        ).bind(
            keys.handle,
            keys.folded,
            keys.skeleton,
            now,
            id,
            old.handle,
            now - 30 * DAY,
            keys.folded,
            keys.skeleton,
        ),
        env.DB.prepare(
            `INSERT OR IGNORE INTO held_handles(folded,skeleton,until_ms) SELECT ?,?,? WHERE EXISTS
      (SELECT 1 FROM players WHERE id=? AND renamed=? AND handle=? AND (folded<>? OR skeleton<>?))`,
        ).bind(old.folded, old.skeleton, now + 90 * DAY, id, now, keys.handle, old.folded, old.skeleton),
    ]);
    if (!changed[1].meta.changes) throw new ApiError(409, "That handle is unavailable.");
    return respond({ id, handle: keys.handle });
}

export async function exportPlayer(env: Env, player: Player): Promise<Response> {
    const [rounds, contacts, blocks, reports, ranks, matches, messages, arcade] =
        await env.DB.batch([
            env.DB.prepare(
                "SELECT r.id,r.style,r.size,r.seed,r.started,r.finished,r.points,r.word_count,r.review,t.traces FROM rounds r LEFT JOIN round_replays t ON t.round_id=r.id WHERE r.player=? ORDER BY started",
            ).bind(player.id),
            env.DB.prepare(
                "SELECT first_id,second_id,requester,accepted,created FROM contacts WHERE first_id=? OR second_id=?",
            ).bind(player.id, player.id),
            env.DB.prepare("SELECT target FROM blocks WHERE owner=?").bind(player.id),
            env.DB.prepare("SELECT id,subject,reason,created FROM reports WHERE reporter=?").bind(player.id),
            env.DB.prepare("SELECT size,value,deviation,volatility,played FROM ratings WHERE player=?").bind(
                player.id,
            ),
            env.DB.prepare("SELECT id,size,format,opens,ends,forfeit FROM matches WHERE a=? OR b=?").bind(
                player.id,
                player.id,
            ),
            env.DB.prepare(
                "SELECT id,recipient,phrase,content,state,sent FROM messages WHERE sender=? ORDER BY sent",
            ).bind(player.id),
            env.DB.prepare(
                "SELECT id,kind,seed,week,started,finished,points,words,elapsed_ms,clears,review FROM arcade_runs WHERE player=? ORDER BY started",
            ).bind(player.id),
        ]);
    return respond({
        player,
        rounds: rounds.results,
        contacts: contacts.results,
        blocks: blocks.results,
        reports: reports.results,
        ratings: ranks.results,
        matches: matches.results,
        messages: messages.results,
        arcade: arcade.results,
    });
}

export async function deletePlayer(request: Request, env: Env, player: Player): Promise<Response> {
    const body = await readBody(request, 1024);
    if (body.confirmHandle !== player.handle)
        throw new ApiError(400, "Enter your current handle to delete this online profile.");
    await env.DB.prepare("DELETE FROM players WHERE id=?").bind(player.id).run();
    return respond({ deleted: true });
}
