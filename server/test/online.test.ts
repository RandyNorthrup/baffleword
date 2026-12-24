// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { describe, expect, it } from "vitest";
import { createHash } from "node:crypto";
import { readFileSync } from "node:fs";
import worker from "../src/worker.ts";
import { profile } from "./database.ts";
import { randomToken, type Env } from "../src/http.ts";
import { CONSENT } from "../src/accounts.ts";
import { dictionaryHash } from "../src/rounds.ts";
import { dailySeed } from "../src/rules.ts";
import { handleKeys, newHandleKeys } from "../src/handles.ts";
import moderation from "../src/moderation.json";

function client(env: Env) {
    return async function (path: string, method = "GET", body?: object, access?: string) {
        const headers = new Headers();
        if (access) headers.set("authorization", "Bearer " + access);
        if (body) headers.set("content-type", "application/json");
        const res = await worker.fetch(
            new Request("http://localhost/v1/" + path, {
                method,
                headers,
                body: body ? JSON.stringify(body) : undefined,
            }),
            env,
        );
        return { status: res.status, data: (await res.json()) as any };
    };
}

describe("online score and player lifecycle", () => {
    it("keeps the installed desktop and server dictionaries identical", () => {
        const wordFile = readFileSync(
            new URL("../../src/Baffleword.App/Assets/WordLists/english.txt", import.meta.url),
        );
        expect(createHash("sha256").update(wordFile).digest("hex")).toBe(dictionaryHash);
    });
    it("creates two devices, rotates a session, verifies paths, ranks a score once, blocks a friend and deletes the account", async () => {
        const { env, db } = profile();
        try {
            const api = client(env);
            const proof = randomToken();
            const a = (await api("players", "POST", { handle: "Rowan", deviceProof: proof, consent: CONSENT }))
                .data;
            const b = (
                await api("players", "POST", {
                    handle: "Juniper",
                    deviceProof: randomToken(),
                    consent: CONSENT,
                })
            ).data;
            expect(a.player.handle).toBe("Rowan");
            expect(
                (
                    await api("players", "POST", {
                        handle: "rowan",
                        deviceProof: randomToken(),
                        consent: CONSENT,
                    })
                ).status,
            ).toBe(409);
            expect(
                (await api("players", "POST", { handle: "Rowan", deviceProof: proof, consent: CONSENT })).data
                    .player.id,
            ).toBe(a.player.id);
            const rotated = (await api("sessions/refresh", "POST", { refresh: a.refresh })).data;
            const access = rotated.access;
            const round = (
                await api(
                    "rounds",
                    "POST",
                    { style: "seeded", size: 4, seed: "000000000000002a", dictionaryHash },
                    access,
                )
            ).data;
            expect(round.board[1]).toBe("P");
            const body = { token: round.token, traces: [{ path: [1, 5, 6, 7], elapsedMs: 500 }] };
            expect((await api("rounds/" + round.id + "/finish", "POST", body, b.access)).status).toBe(403);
            expect((await api("rounds/" + round.id + "/finish", "POST", body, access)).data.points).toBe(1);
            expect((await api("rounds/" + round.id + "/finish", "POST", body, access)).status).toBe(200);
            expect(
                (await api("rounds/" + round.id + "/finish", "POST", { ...body, traces: [] }, access)).status,
            ).toBe(409);
            const daily = { style: "daily", size: 4, dictionaryHash };
            expect((await api("rounds", "POST", daily, access)).status).toBe(201);
            expect((await api("rounds", "POST", daily, access)).status).toBe(409);
            expect((await api("friends/request", "POST", { handle: "Juniper" }, access)).status).toBe(200);
            expect(
                (await api("friends/accept", "POST", { handle: "Rowan" }, b.access)).data.friends[0].accepted,
            ).toBe(1);
            const ranks = "standings?style=seeded&size=4&key=000000000000002a";
            expect(
                (await api(ranks + "&scope=friends", "GET", undefined, b.access)).data.entries[0].handle,
            ).toBe("Rowan");
            expect(
                (await api("friends/block", "POST", { handle: "Rowan" }, b.access)).data.friends,
            ).toHaveLength(0);
            expect((await api(ranks, "GET", undefined, b.access)).data.entries).toHaveLength(0);
            expect((await api("me/handle", "POST", { handle: "Rainleaf" }, access)).data.handle).toBe(
                "Rainleaf",
            );
            expect(
                (
                    await api("players", "POST", {
                        handle: "Rowan",
                        deviceProof: randomToken(),
                        consent: CONSENT,
                    })
                ).status,
            ).toBe(409);
            expect((await api("me/export", "GET", undefined, access)).data.rounds).toHaveLength(2);
            expect((await api("me", "DELETE", { confirmHandle: "Rainleaf" }, access)).status).toBe(200);
            expect((await api("me", "GET", undefined, access)).status).toBe(401);
            expect((await api(ranks)).data.entries).toHaveLength(0);
        } finally {
            db.close();
        }
    });
    it("closes a session whose exchanged token is used again", async () => {
        const { env, db } = profile();
        try {
            const api = client(env);
            const a = (await api("players", "POST", { handle: "Rowan", deviceProof: randomToken(), consent: CONSENT }))
                .data;
            const next = (await api("sessions/refresh", "POST", { refresh: a.refresh })).data;
            expect((await api("me", "GET", undefined, next.access)).status).toBe(200);
            expect((await api("sessions/refresh", "POST", { refresh: a.refresh })).status).toBe(401);
            expect((await api("me", "GET", undefined, next.access)).status).toBe(401);
            expect((await api("sessions/refresh", "POST", { refresh: next.refresh })).status).toBe(401);
        } finally {
            db.close();
        }
    });
    it("replaces a recovery key and signs every other device out", async () => {
        const { env, db } = profile();
        try {
            const api = client(env);
            const leaked = randomToken(),
                fresh = randomToken();
            const join = (deviceProof: string, handle = "Rowan") =>
                api("players", "POST", { handle, deviceProof, consent: CONSENT });
            const mine = (await join(leaked)).data;
            const other = (await join(leaked)).data;
            expect((await api("me/device-key", "POST", { deviceProof: fresh }, mine.access)).status).toBe(200);
            expect((await api("me", "GET", undefined, other.access)).status).toBe(401);
            expect((await api("me", "GET", undefined, mine.access)).status).toBe(200);
            expect((await join(fresh)).data.player.id).toBe(mine.player.id);
            // The old key no longer opens the profile: it can only ask for a new one, and the name is taken.
            expect((await join(leaked)).status).toBe(409);
        } finally {
            db.close();
        }
    });
    it("deals the ranked Daily from a private seed that stays the same all day", async () => {
        const { env, db } = profile();
        try {
            const api = client(env);
            const seeds = [];
            for (const handle of ["Rowan", "Juniper"]) {
                const { access } = (
                    await api("players", "POST", { handle, deviceProof: randomToken(), consent: CONSENT })
                ).data;
                seeds.push(
                    (await api("rounds", "POST", { style: "daily", size: 4, dictionaryHash }, access)).data.seed,
                );
            }
            expect(seeds[0]).toBe(seeds[1]);
            const open = await dailySeed(new Date().toISOString().slice(0, 10), 4);
            expect(seeds[0]).not.toBe(open.toString(16).padStart(16, "0"));
        } finally {
            db.close();
        }
    });
    it("renames and suspends a reported profile, and restores exactly its verified scores", async () => {
        const { env, db } = profile();
        env.MODERATION_SECRET = randomToken();
        try {
            const api = client(env);
            const a = (await api("players", "POST", { handle: "Rowan", deviceProof: randomToken(), consent: CONSENT }))
                .data;
            const act = (decision: string) =>
                api("moderation", "POST", { kind: "player", id: a.player.id, decision }, env.MODERATION_SECRET);
            for (const [id, review] of [
                ["good", 0],
                ["bad", 2],
            ])
                db.prepare(
                    "INSERT INTO rounds(id,player,style,size,seed,board_key,started,finished,points,word_count,last_ms,review) VALUES(?,?,'tournament',4,'0','',0,1,5,1,1,?)",
                ).run(id, a.player.id, review);
            const table = async () => (await api("standings?style=tournament&size=4")).data.entries;
            expect((await act("rename")).status).toBe(200);
            expect((await table())[0].handle).toMatch(/^Player_/);
            expect(
                (await api("players", "POST", { handle: "Rowan", deviceProof: randomToken(), consent: CONSENT }))
                    .status,
            ).toBe(409);
            expect((await act("suspend")).status).toBe(200);
            expect(await table()).toHaveLength(0);
            expect((await api("me", "GET", undefined, a.access)).status).toBe(401);
            expect((await act("restore")).status).toBe(200);
            expect((await table())[0].points).toBe(5);
            expect(db.prepare("SELECT review FROM rounds WHERE id='bad'").get()!.review).toBe(2);
        } finally {
            db.close();
        }
    });
    it("keeps a suspended profile signed out", async () => {
        const { env, db } = profile();
        try {
            const api = client(env);
            const proof = randomToken();
            const join = () => api("players", "POST", { handle: "Rowan", deviceProof: proof, consent: CONSENT });
            await join();
            db.prepare("UPDATE players SET suspended=1").run();
            expect(await join()).toMatchObject({ status: 403, data: { message: /suspended/ } });
        } finally {
            db.close();
        }
    });
    it("refuses a blocked word written with letters of another script, and still finds the player", async () => {
        const blocked = moderation.strong.find((word) => /^[a-z]{4,10}$/.test(word) && word.includes("a"))!;
        const disguised = blocked.replace("a", "\u0430");
        expect(() => newHandleKeys(disguised)).toThrow("different public handle");
        expect(() => newHandleKeys("\u0430dmin")).toThrow("different public handle");
        expect(handleKeys(disguised).handle).toBe(disguised);
        expect(newHandleKeys("Анна").handle).toBe("Анна");
    });
    it("reserves both case-folded and visually confusable public handles", async () => {
        const { env, db } = profile();
        try {
            const api = client(env);
            expect(
                (
                    await api("players", "POST", {
                        handle: "Rand1",
                        deviceProof: randomToken(),
                        consent: CONSENT,
                    })
                ).status,
            ).toBe(201);
            expect(
                (
                    await api("players", "POST", {
                        handle: "RandI",
                        deviceProof: randomToken(),
                        consent: CONSENT,
                    })
                ).status,
            ).toBe(409);
        } finally {
            db.close();
        }
    });
});
