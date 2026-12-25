// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { describe, expect, it } from "vitest";
import site from "../../site/src/worker.js";

function visit(url: string, body: string, headers: Record<string, string>) {
    const env = { ASSETS: { fetch: async () => new Response(body, { headers }) } };
    return site.fetch(new Request(url), env);
}

describe("the website", () => {
    it.each(["/", "/privacy/", "/support/"])("keeps Cloudflare from adding scripts to %s", async (path) => {
        const page = await visit("https://baffleword.com" + path, "<p>Page</p>", {
            "content-type": "text/html; charset=utf-8",
            "cache-control": "public, max-age=0, must-revalidate",
        });
        expect(page.headers.get("cache-control")).toBe(
            "public, max-age=0, must-revalidate, no-transform",
        );
        expect(page.headers.get("content-security-policy")).toContain("default-src 'none'");
        expect(await page.text()).toBe("<p>Page</p>");
    });

    it("lets browsers keep pictures for a day", async () => {
        const picture = await visit("https://baffleword.com/img/hero.webp", "", { "content-type": "image/webp" });
        expect(picture.headers.get("cache-control")).toBe("public, max-age=86400");
    });

    it("sends www visitors to the main address", async () => {
        const answer = await visit("https://www.baffleword.com/support/?a=1", "", {});
        expect(answer.status).toBe(301);
        expect(answer.headers.get("location")).toBe("https://baffleword.com/support/?a=1");
    });
});
