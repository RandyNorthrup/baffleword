// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import {
    ApiError,
    digest,
    randomToken,
    readBody,
    respond,
    signingKey,
    uuidv7,
    encode,
    type Env,
} from "./http.ts";
import { createSession, type Player } from "./accounts.ts";

export function hasMail(env: Env): boolean {
    return !!(env.EMAIL && env.EMAIL_FROM);
}
export async function requestEmail(request: Request, env: Env, owner?: string) {
    if (!hasMail(env)) throw new ApiError(503, "Email recovery is unavailable on this service.");
    const body = await readBody(request, 1024);
    if (
        typeof body.address !== "string" ||
        body.address.length > 254 ||
        !/^[^\s@<>]+@[^\s@<>]+\.[^\s@<>]+$/u.test(body.address)
    )
        throw new ApiError(400, "Enter a valid email address.");
    const address = body.address.trim().toLowerCase();
    const key = encode(
        new Uint8Array(
            await crypto.subtle.sign(
                "HMAC",
                await signingKey(env),
                new TextEncoder().encode("email:" + address),
            ),
        ),
    );
    const player =
        owner ??
        (await env.DB.prepare("SELECT player FROM recovery_emails WHERE email_key=?")
            .bind(key)
            .first<string>("player"));
    const sent = await env.DB.prepare("SELECT COUNT(*) AS n FROM email_tokens WHERE email_key=? AND expires>?")
        .bind(key, Date.now() - 3000000)
        .first<number>("n");
    if (player && (sent ?? 0) < 3) {
        const token = randomToken(),
            purpose = owner ? "verify" : "recover";
        await env.DB.prepare(
            "INSERT INTO email_tokens(token_hash,purpose,player,email_key,expires) VALUES(?,?,?,?,?)",
        )
            .bind(await digest("email-token:" + token), purpose, player, key, Date.now() + 600000)
            .run();
        await env.EMAIL!.send({
            from: env.EMAIL_FROM!,
            to: address,
            subject: owner ? "Confirm your Baffleword recovery address" : "Recover your Baffleword profile",
            text:
                "Paste this one-time code in Baffleword’s Online play screen within ten minutes.\n\n" +
                token +
                "\n\nRecovery instructions: https://baffleword.com/recover/#" +
                token +
                "\n\nIf you did not request this, you can ignore this message.",
        });
    }
    return respond({
        message: owner
            ? "Check your email for a confirmation code."
            : "If that address is connected to a profile, a recovery code is on its way.",
    });
}

export async function redeemEmail(request: Request, env: Env, owner?: string) {
    const body = await readBody(request, 1024);
    if (typeof body.code !== "string" || !/^[\w-]{43}$/.test(body.code))
        throw new ApiError(400, "Enter the one-time email code.");
    const recovering = !owner;
    if (recovering && (typeof body.deviceProof !== "string" || !/^[\w-]{43}$/.test(body.deviceProof)))
        throw new ApiError(400, "A new device credential is required.");
    const token = await digest("email-token:" + body.code),
        now = Date.now(),
        marker = uuidv7();
    const row = await env.DB.prepare(
        "SELECT player,email_key FROM email_tokens WHERE token_hash=? AND purpose=? AND expires>? AND consumed IS NULL",
    )
        .bind(token, recovering ? "recover" : "verify", now)
        .first<{ player: string; email_key: string }>();
    if (!row || (owner && row.player !== owner))
        throw new ApiError(401, "This code has expired or was already used.");
    const proof = recovering ? await digest("device:" + body.deviceProof) : null;
    const guard = env.DB.prepare(
        "UPDATE email_tokens SET consumed=? WHERE token_hash=? AND expires>? AND consumed IS NULL",
    ).bind(marker, token, now);
    if (recovering) {
        const result = await env.DB.batch([
            guard,
            env.DB.prepare(
                `INSERT OR IGNORE INTO devices(proof_hash,player,created)
      SELECT ?,?,? WHERE EXISTS(SELECT 1 FROM email_tokens WHERE token_hash=? AND consumed=?)
      AND NOT EXISTS(SELECT 1 FROM players WHERE device_hash=? AND id<>?)`,
            ).bind(proof, row.player, now, token, marker, proof, row.player),
        ]);
        if (
            !result[0].meta.changes ||
            !(await env.DB.prepare("SELECT 1 FROM devices WHERE proof_hash=? AND player=?")
                .bind(proof, row.player)
                .first())
        )
            throw new ApiError(409, "Request a new recovery code.");
        const player = await env.DB.prepare("SELECT id,handle FROM players WHERE id=?")
            .bind(row.player)
            .first<Player>();
        if (!player) throw new ApiError(404, "Profile not found.");
        return respond(await createSession(env, player));
    }
    const result = await env.DB.batch([
        guard,
        env.DB.prepare(
            `INSERT INTO recovery_emails(email_key,player) SELECT ?,? WHERE EXISTS(SELECT 1 FROM email_tokens WHERE token_hash=? AND consumed=?)
    AND NOT EXISTS(SELECT 1 FROM recovery_emails WHERE email_key=? AND player<>?) ON CONFLICT(player) DO UPDATE SET email_key=excluded.email_key`,
        ).bind(row.email_key, row.player, token, marker, row.email_key, row.player),
    ]);
    if (!result[0].meta.changes || !result[1].meta.changes)
        throw new ApiError(409, "This address could not be linked.");
    return respond({ verified: true });
}
