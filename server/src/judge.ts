// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import type { Env } from "./http.ts";

const PORT = 8080;
const IDLE_MS = 10 * 60_000;
const START_MS = 30_000;
const RETRY_MS = 250;

/** Runs the private .NET Arcade verifier in a container that sleeps when nobody is playing ranked Arcade. */
export class ArcadeJudge {
    constructor(
        private readonly ctx: DurableObjectState,
        private readonly env: Env,
    ) {}

    async fetch(request: Request): Promise<Response> {
        const container = this.ctx.container;
        if (!container) return new Response(null, { status: 503 });
        this.start(container);
        await container.setInactivityTimeout(IDLE_MS);
        const { pathname } = new URL(request.url);
        if (pathname === "/wake") return new Response(null, { status: 204 });

        // A replay changes nothing in the verifier, so it is safe to send again while the container starts.
        const body = await request.arrayBuffer();
        const until = Date.now() + START_MS;
        for (;;) {
            try {
                return await container.getTcpPort(PORT).fetch("http://arcade.internal" + pathname, {
                    method: request.method,
                    headers: request.headers,
                    body,
                });
            } catch (error) {
                if (Date.now() >= until) throw error;
                await new Promise((resolve) => setTimeout(resolve, RETRY_MS));
                this.start(container);
            }
        }
    }

    private start(container: Container): void {
        if (container.running) return;
        container.start({ enableInternet: false, env: { BAFFLEWORD_JUDGE_KEY: this.env.JUDGE_KEY! } });
    }
}

/** The hosted verifier when its container is bound, or the one a local service was given. */
export function judge(env: Env): Pick<Fetcher, "fetch"> | undefined {
    return env.JUDGE ? env.JUDGE.get(env.JUDGE.idFromName("arcade")) : env.ARCADE_JUDGE;
}

/** Starts the verifier early in a run, so that the finished recording does not wait for it. */
export async function wakeJudge(env: Env): Promise<void> {
    if (!env.JUDGE) return;
    try {
        await judge(env)!.fetch("https://arcade.internal/wake", { method: "POST" });
    } catch (error) {
        console.error("Private Arcade verifier start", error instanceof Error ? error.name : "Error");
    }
}
