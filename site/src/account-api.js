// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
const routes = new Set(["redeem", "profile", "export", "delete", "options"]);
export async function accountApi(request, env) {
    const url = new URL(request.url);
    if (!url.pathname.startsWith("/account/api/")) return null;
    const action = url.pathname.slice("/account/api/".length);
    if (!routes.has(action)) return new Response(null, { status: 404 });
    if (request.headers.has("origin") && request.headers.get("origin") !== url.origin)
        return new Response(null, { status: 403 });
    const upstream = new URL(
        action === "options" ? "/v1/status" : "/v1/web/" + action,
        env.ONLINE_ORIGIN || "https://api.baffleword.com",
    );
    const headers = new Headers();
    headers.set("accept-encoding", "identity");
    for (const name of ["authorization", "content-type"]) {
        const value = request.headers.get(name);
        if (value) headers.set(name, value);
    }
    // A service binding keeps the visitor's own address for the rate limits; Cloudflare sets it on a public request.
    const visitor = request.headers.get("cf-connecting-ip");
    const service = env.ONLINE_ORIGIN ? null : env.GAME_API;
    if (service && visitor) headers.set("cf-connecting-ip", visitor);
    try {
        const options = {
            method: request.method,
            headers,
            body: request.body,
            duplex: "half",
            redirect: "manual",
        };
        const result = service
            ? await service.fetch(upstream, options)
            : await fetch(upstream, options);
        if (action === "options" && result.ok) {
            const body = await result.json();
            return Response.json(
                { siteKey: body.turnstileSiteKey ?? null },
                { headers: { "cache-control": "no-store" } },
            );
        }
        const reply = new Response(result.body, result);
        reply.headers.set("cache-control", "no-store");
        return reply;
    } catch {
        return Response.json(
            { message: "The online service is unavailable." },
            { status: 503, headers: { "cache-control": "no-store" } },
        );
    }
}
