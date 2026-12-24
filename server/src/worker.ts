// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { webCode, webAccount } from "./web-account.ts";
import { exportFile } from "./export.ts";
import { maintainArchives } from "./archive.ts";
import { ApiError, digest, respond, readBody, type Env } from "./http.ts";
import {
    CONSENT,
    deletePlayer,
    device,
    exportPlayer,
    refresh,
    rename,
    replaceDeviceKey,
    signedIn,
} from "./accounts.ts";
import { contacts, contactAction, report } from "./contacts.ts";
import { dictionaryHash, finishRound, startRound } from "./rounds.ts";
import { standings } from "./standings.ts";

import { cachedTable, publicProfile, streaks } from "./public.ts";
import { arcadeInput, arcadeRanks, hasJudge, startArcade } from "./arcade.ts";
import { hasMail, requestEmail, redeemEmail } from "./identities.ts";
import { findMatch, pollQueue, queue, state, submitMatchWord, concede } from "./matches.ts";
import { events, eventRanks, enterEvent, current as currentEvent } from "./events.ts";
import { chat, phrases, moderate, preferences } from "./chat.ts";
export { MatchRoom, MatchmakingQueue } from "./live.ts";
export { ArcadeJudge } from "./judge.ts";

async function limit(request: Request, env: Env, group: string, maximum: number): Promise<void> {
    const windowMs = 60_000;
    const minute = Math.floor(Date.now() / windowMs);
    const address = request.headers.get("CF-Connecting-IP") ?? "local";
    const bucket = await digest(env.AUTH_SECRET + ":" + group + ":" + minute + ":" + address);
    const value = await env.DB.prepare(
        `INSERT INTO rate_limits(bucket,hits,until_ms) VALUES(?,1,?)
    ON CONFLICT(bucket) DO UPDATE SET hits=hits+1 RETURNING hits`,
    )
        .bind(bucket, (minute + 2) * windowMs)
        .first<number>("hits");
    if (value !== null && value > maximum)
        throw new ApiError(429, "Please wait a minute before trying again.");
}

async function route(request: Request, env: Env): Promise<Response> {
    const url = new URL(request.url);
    const path = url.pathname;
    const method = request.method;
    if (path === "/v1/status" && method === "GET") {
        await env.DB.prepare("SELECT id FROM players LIMIT 1").first();
        return respond({
            online: true,
            consent: CONSENT,
            turnstileSiteKey: env.TURNSTILE_SECRET ? (env.TURNSTILE_SITE_KEY ?? null) : null,
            dictionaryHash,
            emailRecovery: hasMail(env),
            friendText: !!env.MODERATION_SECRET,
            arcade: hasJudge(env),
        });
    }
    if (path === "/v1/players" && method === "POST") {
        await limit(request, env, "device", 12);
        return device(request, env);
    }
    if (path === "/v1/sessions/refresh" && method === "POST") {
        await limit(request, env, "refresh", 30);
        return refresh(request, env);
    }
    if (path === "/v1/recovery/email" && method === "POST") {
        await limit(request, env, "email", 4);
        return requestEmail(request, env);
    }
    if (path === "/v1/recovery/redeem" && method === "POST") {
        await limit(request, env, "redeem", 12);
        return redeemEmail(request, env);
    }
    const publicPlayer = /^\/v1\/public\/players\/([^/]+)$/.exec(path);
    if (publicPlayer && method === "GET") return publicProfile(env, decodeURIComponent(publicPlayer[1]));
    if (path === "/v1/streaks" && method === "GET") {
        const me = request.headers.has("authorization") ? await signedIn(request, env) : undefined;
        return cachedTable(request, env, () => streaks(url, env, me?.id));
    }
    if (path === "/v1/arcade/standings" && method === "GET") {
        const me = request.headers.has("authorization") ? await signedIn(request, env) : undefined;
        return arcadeRanks(url, env, me?.id);
    }
    if (path === "/v1/standings" && method === "GET") {
        const me = request.headers.has("authorization") ? await signedIn(request, env) : undefined;
        return cachedTable(request, env, () => standings(url, env, me));
    }
    if (path === "/v1/moderation") return moderate(request, env);
    const web = /^\/v1\/web\/(redeem|profile|export|delete)$/.exec(path);
    if (web) {
        if (web[1] === "redeem") await limit(request, env, "web-account", 12);
        return webAccount(request, env, web[1]);
    }
    const player = await signedIn(request, env);
    if (path === "/v1/me/web-code" && method === "POST") return webCode(env, player.id);
    if (path === "/v1/arcade/rounds" && method === "POST") {
        await limit(request, env, "arcade-start", 15);
        return startArcade(request, env, player.id);
    }
    const tape = /^\/v1\/arcade\/rounds\/([0-9a-f-]{36})\/(?:chunks\/(\d+)|(finish))$/.exec(path);
    if (tape && method === "POST") {
        await limit(request, env, "arcade-input", 100);
        return arcadeInput(request, env, player.id, tape[1], tape[2] ?? tape[3]);
    }
    if (path === "/v1/me/email" && method === "POST") {
        await limit(request, env, "email", 4);
        return requestEmail(request, env, player.id);
    }
    if (path === "/v1/me/email/verify" && method === "POST") return redeemEmail(request, env, player.id);
    if (path === "/v1/matchmaking") {
        if (method === "GET") {
            if (!env.QUEUE) return respond(await pollQueue(env, player.id));
            return env.QUEUE.get(env.QUEUE.idFromName("rated")).fetch("https://queue.internal/poll", {
                headers: { "X-Game-Player": player.id },
            });
        }
        if (method === "DELETE") {
            // A cancellation racing a pairing before the reveal carries no rating penalty.
            await env.DB.batch([
                env.DB.prepare("DELETE FROM queue WHERE player=?").bind(player.id),
                env.DB.prepare(
                    "UPDATE matches SET forfeit=?,settlement='cancelled' WHERE (a=? OR b=?) AND opens>? AND settlement IS NULL",
                ).bind(player.id, player.id, player.id, Date.now()),
            ]);
            return respond(await findMatch(env, player.id));
        }
        if (method === "POST") {
            await limit(request, env, "matchmaking", 45);
            const data = await readBody(request, 1024);
            if (env.QUEUE) {
                const stub = env.QUEUE.get(env.QUEUE.idFromName("rated"));
                return stub.fetch("https://queue.internal/join", {
                    method: "POST",
                    headers: { "X-Game-Player": player.id, "content-type": "application/json" },
                    body: JSON.stringify(data),
                });
            }
            return respond(await queue(env, player.id, data.size, data.format));
        }
    }
    const live = /^\/v1\/matches\/([0-9a-f-]{36})(?:\/(word|concede|socket))?$/.exec(path);
    if (live) {
        const [, id, action] = live;
        if (action === "socket" && method === "GET" && env.ROOMS) {
            const headers = new Headers({
                "X-Game-Player": player.id,
                "X-Game-Match": id,
                Upgrade: "websocket",
            });
            return env.ROOMS.get(env.ROOMS.idFromName(id)).fetch("https://room.internal/socket", { headers });
        }
        if (!action && method === "GET") return respond(await state(env, id, player.id));
        if (method === "POST" && (action === "word" || action === "concede")) {
            await limit(request, env, "match-words", 160);
            const body = action === "word" ? await readBody(request, 2048) : {};
            if (env.ROOMS)
                return env.ROOMS.get(env.ROOMS.idFromName(id)).fetch("https://room.internal/" + action, {
                    method: "POST",
                    headers: {
                        "X-Game-Player": player.id,
                        "X-Game-Match": id,
                        "content-type": "application/json",
                    },
                    body: JSON.stringify(body),
                });
            return respond(
                action === "word"
                    ? await submitMatchWord(env, id, player.id, body.path)
                    : await concede(env, id, player.id),
            );
        }
    }
    if (path === "/v1/events" && method === "GET") return events(env, player.id);
    const event = /^\/v1\/events\/(\d{4}-\d{2}-\d{2})\/(standings|enter)$/.exec(path);
    if (event?.[2] === "standings" && method === "GET") return eventRanks(env, event[1]);
    if (event?.[2] === "enter" && method === "POST") {
        const submission = await readBody(request, 1024);
        if (submission.dictionaryHash !== dictionaryHash)
            throw new ApiError(409, "Update the installed ranked dictionary.");
        return enterEvent(env, event[1], player.id, submission.stage);
    }
    if (path === "/v1/me/chat" && method === "POST") return preferences(request, env, player.id);
    if (path === "/v1/chat/phrases" && method === "GET") return respond({ phrases });
    if (path === "/v1/chat" && (method === "GET" || method === "POST")) {
        if (method === "POST") await limit(request, env, "chat", 24);
        return chat(request, env, player.id);
    }
    if (path === "/v1/ratings" && method === "GET")
        return respond({
            ratings: (
                await env.DB.prepare(
                    "SELECT size,value,deviation,played FROM ratings WHERE player=? ORDER BY size",
                )
                    .bind(player.id)
                    .all()
            ).results,
        });

    if (path === "/v1/me" && method === "GET")
        return respond({
            id: player.id,
            handle: player.handle,
            allowFriendText: !!(await env.DB.prepare("SELECT allow_friend_text FROM players WHERE id=?")
                .bind(player.id)
                .first<number>("allow_friend_text")),
            emailRecovery: hasMail(env),
            friendText: !!env.MODERATION_SECRET,
            emailVerified: !!(await env.DB.prepare("SELECT 1 FROM recovery_emails WHERE player=?")
                .bind(player.id)
                .first()),
        });
    if (path === "/v1/me" && method === "DELETE") return deletePlayer(request, env, player);
    if (path === "/v1/me/handle" && method === "POST") return rename(request, env, player.id);
    if (path === "/v1/me/device-key" && method === "POST") {
        await limit(request, env, "device-key", 6);
        return replaceDeviceKey(request, env, player);
    }
    if (path === "/v1/me/export/file" && method === "GET") return exportFile(env, player.id);
    if (path === "/v1/me/export" && method === "GET")
        return exportPlayer(env, { id: player.id, handle: player.handle });
    if (path === "/v1/sessions/current" && method === "DELETE") {
        await env.DB.prepare("DELETE FROM sessions WHERE id=?").bind(player.session).run();
        return respond({ signedOut: true });
    }
    if (path === "/v1/rounds" && method === "POST") {
        await limit(request, env, "rounds", 60);
        return startRound(request, env, player);
    }
    const finish = /^\/v1\/rounds\/([0-9a-f-]{36})\/finish$/.exec(path);
    if (finish && method === "POST") return finishRound(request, env, player, finish[1]);
    if (path === "/v1/friends" && method === "GET") return contacts(env, player.id);
    if (path.startsWith("/v1/friends/") && method === "POST") {
        await limit(request, env, "contacts", 45);
        return contactAction(request, env, player.id, path.slice("/v1/friends/".length));
    }
    if (path === "/v1/reports" && method === "POST") {
        await limit(request, env, "reports", 10);
        return report(request, env, player.id);
    }
    throw new ApiError(404, "This online feature could not be found.");
}

export default {
    async fetch(request: Request, env: Env): Promise<Response> {
        try {
            return await route(request, env);
        } catch (error) {
            if (error instanceof ApiError) return respond({ message: error.message }, error.status);
            console.error("Baffleword online operation failed", {
                method: request.method,
                category: error instanceof Error ? error.name : "Error",
            });
            return respond({ message: "Online play is temporarily unavailable." }, 503);
        }
    },
    async scheduled(_event: ScheduledController, env: Env): Promise<void> {
        // Retention below runs whatever happens to the replay bucket.
        for (const [task, work] of [
            ["archive", maintainArchives],
            ["event", currentEvent],
        ] as const) {
            try {
                await work(env);
            } catch (error) {
                console.error("Baffleword scheduled task failed", {
                    task,
                    category: error instanceof Error ? error.name : "Error",
                });
            }
        }
        const now = Date.now();
        await env.DB.batch([
            env.DB.prepare("DELETE FROM rate_limits WHERE until_ms<?").bind(now),
            env.DB.prepare("DELETE FROM arcade_chunks WHERE expires<=?").bind(now),
            env.DB.prepare("DELETE FROM arcade_runs WHERE finished IS NULL AND started<?").bind(
                now - 7 * 86_400_000,
            ),
            env.DB.prepare("DELETE FROM reports WHERE created<?").bind(now - 90 * 86_400_000),
            env.DB.prepare("DELETE FROM email_tokens WHERE expires<=?").bind(now),
            env.DB.prepare("DELETE FROM web_codes WHERE expires<=?").bind(now),
            env.DB.prepare("DELETE FROM queue WHERE seen<?").bind(now - 120_000),
            env.DB.prepare("DELETE FROM messages WHERE sent<?").bind(now - 30 * 86_400_000),
            env.DB.prepare("DELETE FROM sessions WHERE expires<?").bind(now),
            env.DB.prepare("DELETE FROM held_handles WHERE until_ms<?").bind(now),
            env.DB.prepare("DELETE FROM round_replays WHERE expire_at<?").bind(now),
            env.DB.prepare("DELETE FROM rounds WHERE finished IS NULL AND started<?").bind(
                now - 7 * 86_400_000,
            ),
        ]);
    },
};
