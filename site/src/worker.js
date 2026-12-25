// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { accountApi } from "./account-api.js";
import { scorePage } from "./score-pages.js";

// Serves baffleword.com from static assets: redirects www to the apex and adds security headers.

const SECURITY_HEADERS = {
    "Content-Security-Policy":
        "default-src 'none'; img-src 'self'; style-src 'self'; font-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'",
    "Strict-Transport-Security": "max-age=31536000; includeSubDomains",
    "X-Content-Type-Options": "nosniff",
    "X-Frame-Options": "DENY",
    "Referrer-Policy": "strict-origin-when-cross-origin",
    "Permissions-Policy": "camera=(), microphone=(), geolocation=(), interest-cohort=()",
    "Cross-Origin-Opener-Policy": "same-origin",
};

const LONG_CACHE = /\.(?:webp|jpg|png|ico|woff2)$/;

export default {
    async fetch(request, env) {
        const url = new URL(request.url);
        if (url.hostname === "www.baffleword.com") {
            url.hostname = "baffleword.com";
            return Response.redirect(url.toString(), 301);
        }

        const asset =
            (await accountApi(request, env)) ??
            (await scorePage(request, env)) ??
            (await env.ASSETS.fetch(request));
        const response = new Response(asset.body, asset);
        for (const [name, value] of Object.entries(SECURITY_HEADERS)) {
            response.headers.set(name, value);
        }
        if (url.pathname === "/leaderboards/" || url.pathname === "/leaderboards") {
            response.headers.set(
                "Content-Security-Policy",
                SECURITY_HEADERS["Content-Security-Policy"].replace(
                    "form-action 'none'",
                    "form-action 'self'",
                ),
            );
        }
        if (url.pathname === "/account/") {
            response.headers.set(
                "Content-Security-Policy",
                SECURITY_HEADERS["Content-Security-Policy"] +
                    "; script-src 'self' https://challenges.cloudflare.com; connect-src 'self' https://challenges.cloudflare.com; frame-src https://challenges.cloudflare.com",
            );
            response.headers.set("Referrer-Policy", "no-referrer");
            response.headers.set("Cache-Control", "no-store");
        }
        if (url.pathname === "/") {
            response.headers.set(
                "Content-Security-Policy",
                SECURITY_HEADERS["Content-Security-Policy"] + "; script-src 'self'",
            );
        }
        if (url.pathname === "/recover/") {
            response.headers.set(
                "Content-Security-Policy",
                SECURITY_HEADERS["Content-Security-Policy"] + "; script-src 'self'",
            );
            response.headers.set("Referrer-Policy", "no-referrer");
            response.headers.set("Cache-Control", "no-store");
        }
        if (asset.ok && LONG_CACHE.test(url.pathname)) {
            response.headers.set("Cache-Control", "public, max-age=86400");
        }
        // Cloudflare adds its analytics script to pages it is allowed to change. The privacy page promises none.
        if (response.headers.get("Content-Type")?.startsWith("text/html")) {
            response.headers.append("Cache-Control", "no-transform");
        }
        return response;
    },
};
