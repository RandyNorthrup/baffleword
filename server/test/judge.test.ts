// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { afterEach, describe, expect, it, vi } from "vitest";
import { ArcadeJudge, judge, wakeJudge } from "../src/judge.ts";
import type { Env } from "../src/http.ts";

/** A container that refuses connections until it has been asked a few times, as a cold one does. */
function host(refusals = 0) {
    const starts: ContainerStartupOptions[] = [];
    const received: { url: string; authorization: string | null; body: string }[] = [];
    const container = {
        running: false,
        start(options: ContainerStartupOptions) {
            starts.push(options);
            container.running = true;
        },
        setInactivityTimeout: vi.fn(async () => {}),
        getTcpPort: () => ({
            async fetch(url: string, init: RequestInit) {
                if (refusals-- > 0) throw new Error("The container is not listening.");
                const request = new Request(url, init);
                received.push({
                    url,
                    authorization: request.headers.get("authorization"),
                    body: await request.text(),
                });
                return Response.json({ points: 7 });
            },
        }),
    };
    const env = { JUDGE_KEY: "k".repeat(40) } as Env;
    const room = new ArcadeJudge({ container } as unknown as DurableObjectState, env);
    return { room, container, starts, received };
}

const replay = () =>
    new Request("https://arcade.internal/replay", {
        method: "POST",
        headers: { authorization: "k".repeat(40), "content-type": "application/json" },
        body: '{"action":"verify"}',
    });

afterEach(() => vi.useRealTimers());

describe("the hosted Arcade verifier", () => {
    it("starts its container with the private key and no internet, then passes the replay on", async () => {
        const { room, starts, received, container } = host();
        const answer = await room.fetch(replay());
        expect(await answer.json()).toEqual({ points: 7 });
        expect(starts).toEqual([{ enableInternet: false, env: { BAFFLEWORD_JUDGE_KEY: "k".repeat(40) } }]);
        expect(received).toEqual([
            {
                url: "http://arcade.internal/replay",
                authorization: "k".repeat(40),
                body: '{"action":"verify"}',
            },
        ]);
        expect(container.setInactivityTimeout).toHaveBeenCalled();
    });

    it("keeps the whole recording while a cold container starts", async () => {
        const { room, received } = host(3);
        expect((await room.fetch(replay())).status).toBe(200);
        expect(received[0].body).toBe('{"action":"verify"}');
    });

    it("gives up when the container never answers", async () => {
        vi.useFakeTimers();
        const { room } = host(Number.POSITIVE_INFINITY);
        const failed = expect(room.fetch(replay())).rejects.toThrow("not listening");
        await vi.advanceTimersByTimeAsync(31_000);
        await failed;
    });

    it("wakes once without sending a replay", async () => {
        const { room, starts, received } = host();
        const wake = () => room.fetch(new Request("https://arcade.internal/wake", { method: "POST" }));
        expect((await wake()).status).toBe(204);
        await wake();
        expect(starts).toHaveLength(1);
        expect(received).toHaveLength(0);
    });

    it("never stops a run from starting when the verifier cannot wake", async () => {
        const quiet = vi.spyOn(console, "error").mockImplementation(() => {});
        const env = {
            JUDGE: {
                idFromName: () => "arcade",
                get: () => ({ fetch: () => Promise.reject(new Error("down")) }),
            },
        } as unknown as Env;
        await expect(wakeJudge(env)).resolves.toBeUndefined();
        expect(judge(env)).toBeDefined();
        expect(judge({} as Env)).toBeUndefined();
        quiet.mockRestore();
    });
});
