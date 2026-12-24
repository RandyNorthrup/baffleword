// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { ApiError, digest, randomToken, readBody, respond, sign, verify, type Env } from "./http.ts";
import { deletePlayer, type Player } from "./accounts.ts";
import { exportFile } from "./export.ts";

export async function webCode(env: Env, player: string) {
    const code = randomToken();
    await env.DB.prepare("INSERT INTO web_codes(proof,player,expires) VALUES(?,?,?)")
        .bind(await digest("web:" + code), player, Date.now() + 300000)
        .run();
    return respond({ code }, 201);
}

export async function webAccount(request: Request, env: Env, action: string) {
    if (action === "redeem" && request.method === "POST") {
        const body = await readBody(request, 8192);
        if (typeof body.code !== "string" || body.code.length !== 43)
            throw new ApiError(401, "Enter the code from the game.");
        if (env.TURNSTILE_SECRET) {
            if (typeof body.challenge !== "string" || body.challenge.length > 2048)
                throw new ApiError(403, "Complete the sign-in check.");
            const check = await fetch("https://challenges.cloudflare.com/turnstile/v0/siteverify", {
                method: "POST",
                body: new URLSearchParams({ secret: env.TURNSTILE_SECRET, response: body.challenge }),
                redirect: "manual",
                signal: AbortSignal.timeout(5000),
            });
            const result = (await check.json()) as { success: boolean; hostname: string };
            if (!result.success || result.hostname !== (env.WEB_HOST ?? "baffleword.com"))
                throw new ApiError(403, "The sign-in check failed.");
        }
        const player = await env.DB.prepare(
            "DELETE FROM web_codes WHERE proof=? AND expires>? RETURNING player",
        )
            .bind(await digest("web:" + body.code), Date.now())
            .first<string>("player");
        if (!player) throw new ApiError(401, "The code expired or has already been used.");
        return respond({
            access: await sign(env, { use: "web-account", pid: player, exp: Date.now() + 600000 }),
        });
    }
    const auth = request.headers.get("authorization");
    if (!auth?.startsWith("Bearer ")) throw new ApiError(401, "Connect with a code from the game.");
    const claim = await verify(env, auth.slice(7), "web-account");
    const player = await env.DB.prepare("SELECT id,handle FROM players WHERE id=?")
        .bind(claim.pid)
        .first<Player>();
    if (!player) throw new ApiError(401, "This profile is no longer available.");
    if (action === "profile" && request.method === "GET") return respond(player);
    if (action === "export" && request.method === "GET") return exportFile(env, player.id);
    if (action === "delete" && request.method === "DELETE") return deletePlayer(request, env, player);
    throw new ApiError(404, "Unknown account action.");
}
