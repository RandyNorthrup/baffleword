// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { describe, it, expect, vi } from "vitest";
import { profile } from "./database.ts";
import worker from "../src/worker.ts";
import { maintainArchives } from "../src/archive.ts";
import { CONSENT } from "../src/accounts.ts";
import { randomToken } from "../src/http.ts";
import { accountApi } from "../../site/src/account-api.js";

describe("profile tools and record lifecycle", () => {
    it("archives a score, provides a one-use browser session and removes the account's archived recording", async () => {
        const { env, db } = profile();
        const objects = new Map<string, unknown>();
        env.REPLAYS = {
            put: async (key: string, value: unknown) => objects.set(key, value),
            delete: async (keys: string[]) => keys.forEach((k) => objects.delete(k)),
        } as unknown as R2Bucket;
        const site = {
            GAME_API: {
                fetch: (url: URL, options?: RequestInit) => worker.fetch(new Request(url, options), env),
            },
        };
        try {
            const signup = await worker.fetch(
                new Request("https://local/v1/players", {
                    method: "POST",
                    headers: { "content-type": "application/json" },
                    body: JSON.stringify({ handle: "Cedarpeak", deviceProof: randomToken(), consent: CONSENT }),
                }),
                env,
            );
            const user = (await signup.json()) as any;
            db.prepare(
                "INSERT INTO rounds(id,player,style,size,seed,board_key,started,finished,points,word_count,last_ms) VALUES('score',?,'tournament',4,'0','',0,1,5,1,1)",
            ).run(user.player.id);
            db.prepare("INSERT INTO round_replays VALUES('score','[]',?)").run(Date.now() + 50000);
            await maintainArchives(env);
            expect(objects.size).toBe(1);
            const issued = await worker.fetch(
                new Request("https://local/v1/me/web-code", {
                    method: "POST",
                    headers: { authorization: "Bearer " + user.access },
                }),
                env,
            );
            const ticket = (await issued.json()) as { code: string };
            const redeem = () =>
                accountApi(
                    new Request("https://baffleword.com/account/api/redeem", {
                        method: "POST",
                        headers: { "content-type": "application/json", origin: "https://baffleword.com" },
                        body: JSON.stringify(ticket),
                    }),
                    site,
                );
            const session = await (await redeem()).json();
            expect((await redeem()).status).toBe(401);
            const headers = { authorization: "Bearer " + session.access, "content-type": "application/json" };
            const data = await (
                await accountApi(new Request("https://baffleword.com/account/api/export", { headers }), site)
            ).json();
            expect(data.rounds[0].points).toBe(5);
            expect(JSON.stringify(data)).not.toContain(user.refresh);
            const deleted = await accountApi(
                new Request("https://baffleword.com/account/api/delete", {
                    method: "DELETE",
                    headers,
                    body: JSON.stringify({ confirmHandle: "Cedarpeak" }),
                }),
                site,
            );
            expect(deleted.status).toBe(200);
            await maintainArchives(env);
            expect(objects.size).toBe(0);
            expect(
                (await accountApi(new Request("https://baffleword.com/account/api/profile", { headers }), site))
                    .status,
            ).toBe(401);
        } finally {
            db.close();
        }
    });
    it("still applies retention when the replay bucket fails", async () => {
        const { env, db } = profile();
        env.REPLAYS = {
            delete: async () => {
                throw new Error("bucket");
            },
        } as unknown as R2Bucket;
        const quiet = vi.spyOn(console, "error").mockImplementation(() => {});
        try {
            db.prepare("INSERT INTO replay_objects VALUES('old','x',0)").run();
            db.prepare(
                "INSERT INTO players(id,handle,folded,skeleton,device_hash,created,consent,last_seen) VALUES('a','Birch','birch','birch','x',0,'test',0)",
            ).run();
            db.prepare("INSERT INTO sessions(id,player,refresh_hash,expires) VALUES('s','a','h',1)").run();
            db.prepare("INSERT INTO web_codes VALUES('p','a',1)").run();
            await worker.scheduled({} as ScheduledController, env);
            expect(db.prepare("SELECT count(*) AS n FROM sessions").get()!.n).toBe(0);
            expect(db.prepare("SELECT count(*) AS n FROM web_codes").get()!.n).toBe(0);
        } finally {
            quiet.mockRestore();
            db.close();
        }
    });
    it("counts each website visitor against their own sign-in limit", async () => {
        const seen: (string | null)[] = [];
        const site = {
            GAME_API: {
                fetch: async (_: URL, options: RequestInit) => {
                    seen.push(new Headers(options.headers).get("cf-connecting-ip"));
                    return Response.json({});
                },
            },
        };
        await accountApi(
            new Request("https://baffleword.com/account/api/profile", {
                headers: { "cf-connecting-ip": "203.0.113.9" },
            }),
            site,
        );
        expect(seen).toEqual(["203.0.113.9"]);
    });
});
