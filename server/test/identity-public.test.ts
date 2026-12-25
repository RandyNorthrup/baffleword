// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { describe, expect, it, vi } from "vitest";
import { profile } from "./database.ts";
import worker from "../src/worker.ts";
import { CONSENT } from "../src/accounts.ts";
import { randomToken } from "../src/http.ts";
import { scorePage } from "../../site/src/score-pages.js";

describe("account recovery and public records", () => {
    it("verifies an address and redeems a one-time code on a different device", async () => {
        const { env, db } = profile();
        const mailbox: string[] = [];
        // A code can begin or end with a hyphen, so it is found by its place in the mail, on a line of its own.
        const mailedCode = () => mailbox.pop()!.split("\n\n")[1];
        env.EMAIL_FROM = "game@example.invalid";
        env.EMAIL = {
            send: async (message) => {
                mailbox.push(message.text);
            },
        };
        async function api(path: string, body: object, access?: string) {
            const headers = new Headers({ "content-type": "application/json" });
            if (access) headers.set("authorization", "Bearer " + access);
            return worker.fetch(
                new Request("https://local/v1/" + path, {
                    method: "POST",
                    headers,
                    body: JSON.stringify(body),
                }),
                env,
            );
        }
        try {
            const login = (await (
                await api("players", { handle: "Ferncloud", deviceProof: randomToken(), consent: CONSENT })
            ).json()) as any;
            await api("me/email", { address: "player@example.invalid" }, login.access);
            const verify = mailedCode();
            expect((await api("me/email/verify", { code: verify }, login.access)).status).toBe(200);
            await api("recovery/email", { address: "player@example.invalid" });
            const code = mailedCode(),
                proof = randomToken();
            const recovered = (await (
                await api("recovery/redeem", { code, deviceProof: proof })
            ).json()) as any;
            expect(recovered.player.id).toBe(login.player.id);
            expect((await api("recovery/redeem", { code, deviceProof: randomToken() })).status).toBe(401);
            expect(
                (
                    (await (
                        await api("players", { handle: "Ferncloud", deviceProof: proof, consent: CONSENT })
                    ).json()) as any
                ).player.id,
            ).toBe(login.player.id);
        } finally {
            vi.unstubAllGlobals();
            db.close();
        }
    });
    it("renders an online Daily, a public profile and a streak table using only verified scores", async () => {
        const { env, db } = profile();
        const site = { GAME_API: { fetch: (input: URL) => worker.fetch(new Request(input), env) } };
        try {
            db.prepare(
                "INSERT INTO players(id,handle,folded,skeleton,device_hash,created,consent,last_seen) VALUES('a','Maple','maple','maple','x',0,'test',0)",
            ).run();
            for (let n = 0; n < 3; n++) {
                const today = new Date(Date.now() - n * 86400000).toISOString().slice(0, 10);
                db.prepare(
                    "INSERT INTO rounds(id,player,style,size,seed,board_key,daily,started,finished,points,word_count,last_ms) VALUES(?,'a','daily',4,'0000000000000000',?,?,0,?,10,4,9000)",
                ).run("r" + n, today, today, Date.now());
            }
            const ranks = await scorePage(
                new Request("https://baffleword.com/leaderboards/?game=streak&size=4"),
                site,
            );
            expect(await ranks.text()).toContain('href="/players/Maple/"');
            const boardScores = (code: string) =>
                scorePage(new Request("https://baffleword.com/leaderboards/?game=seeded&code=" + code), site);
            expect(await (await boardScores("")).text()).toContain("Show board scores");
            expect((await boardScores("C4-0K3M-9X2Q-HT7B-13")).status).toBe(200);
            expect((await boardScores("C4-0K3M-9X2Q-HT7B-1K")).status).toBe(400);
            const page = await scorePage(new Request("https://baffleword.com/players/Maple/"), site);
            expect(await page.text()).toContain("Recent verified scores");
            const day = new Date().toISOString().slice(0, 10);
            const daily = await scorePage(new Request("https://baffleword.com/daily/" + day + "/"), site);
            expect(await daily.text()).toContain(day);
            const response = await worker.fetch(new Request("https://local/v1/streaks?size=4"), env);
            expect(((await response.json()) as any).entries[0].points).toBe(3);
        } finally {
            db.close();
        }
    });
});
