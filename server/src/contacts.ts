// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { ApiError, readBody, respond, uuidv7, type Env } from "./http.ts";
import { handleKeys } from "./handles.ts";

async function resolveTarget(env: Env, handle: unknown, owner: string): Promise<string> {
    const target = await env.DB.prepare("SELECT id FROM players WHERE folded=?")
        .bind(handleKeys(handle).folded)
        .first<string>("id");
    if (!target || target === owner) throw new ApiError(404, "Player not found.");
    return target;
}

export async function contacts(env: Env, owner: string): Promise<Response> {
    const rows = await env.DB.prepare(
        `SELECT p.id,p.handle,c.accepted,c.requester,
    CASE WHEN c.accepted=1 AND p.last_seen>? THEN 1 ELSE 0 END AS online
    FROM contacts c JOIN players p ON p.id=CASE WHEN c.first_id=? THEN c.second_id ELSE c.first_id END
    WHERE c.first_id=? OR c.second_id=? ORDER BY c.accepted,p.handle`,
    )
        .bind(Date.now() - 180_000, owner, owner, owner)
        .all();
    const blocked = await env.DB.prepare(
        "SELECT p.id,p.handle FROM blocks b JOIN players p ON p.id=b.target WHERE b.owner=? ORDER BY p.handle",
    )
        .bind(owner)
        .all();
    return respond({ friends: rows.results, blocked: blocked.results });
}

export async function contactAction(
    request: Request,
    env: Env,
    owner: string,
    action: string,
): Promise<Response> {
    const body = await readBody(request, 1024);
    const target = await resolveTarget(env, body.handle, owner);
    const [first, second] = [owner, target].sort();
    if (action === "block") {
        await env.DB.batch([
            env.DB.prepare("INSERT OR IGNORE INTO blocks(owner,target) VALUES(?,?)").bind(owner, target),
            env.DB.prepare("DELETE FROM contacts WHERE first_id=? AND second_id=?").bind(first, second),
        ]);
    } else if (action === "unblock") {
        await env.DB.prepare("DELETE FROM blocks WHERE owner=? AND target=?").bind(owner, target).run();
    } else if (action === "remove") {
        await env.DB.prepare("DELETE FROM contacts WHERE first_id=? AND second_id=?").bind(first, second).run();
    } else if (action === "accept") {
        const updated = await env.DB.prepare(
            "UPDATE contacts SET accepted=1 WHERE first_id=? AND second_id=? AND requester=?",
        )
            .bind(first, second, target)
            .run();
        if (!updated.meta.changes) throw new ApiError(404, "Friend request not found.");
    } else if (action === "request") {
        const update = await env.DB.prepare(
            `INSERT INTO contacts(first_id,second_id,requester,created)
      SELECT ?,?,?,? WHERE NOT EXISTS(SELECT 1 FROM blocks WHERE (owner=? AND target=?) OR (owner=? AND target=?))
      ON CONFLICT(first_id,second_id) DO UPDATE SET accepted=CASE WHEN requester<>excluded.requester THEN 1 ELSE accepted END`,
        )
            .bind(first, second, owner, Date.now(), owner, target, target, owner)
            .run();
        if (!update.meta.changes) throw new ApiError(404, "Player not available.");
    } else {
        throw new ApiError(404, "Unknown contact action.");
    }
    return contacts(env, owner);
}

export async function report(request: Request, env: Env, owner: string): Promise<Response> {
    const body = await readBody(request, 3072);
    const target = await resolveTarget(env, body.handle, owner);
    const reasons = ["handle", "chat", "play", "other"];
    if (!reasons.includes(String(body.reason))) throw new ApiError(400, "Choose a report reason.");
    let evidence = typeof body.detail === "string" ? body.detail.slice(0, 500) : null;
    if (body.reason === "chat") {
        const message = await env.DB.prepare(
            "SELECT id,phrase,content FROM messages WHERE recipient=? AND sender=? AND state='visible' ORDER BY sent DESC LIMIT 1",
        )
            .bind(owner, target)
            .first<{ id: string; phrase: string | null; content: string | null }>();
        if (message) {
            evidence = JSON.stringify(message);
            await env.DB.prepare("UPDATE messages SET state='pending' WHERE id=? AND content IS NOT NULL")
                .bind(message.id)
                .run();
        }
    }

    await env.DB.prepare("INSERT INTO reports(id,reporter,subject,reason,evidence,created) VALUES(?,?,?,?,?,?)")
        .bind(uuidv7(), owner, target, body.reason, evidence, Date.now())
        .run();
    return respond({ received: true }, 201);
}
