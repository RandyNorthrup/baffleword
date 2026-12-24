// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { describe, expect, it } from "vitest";
import { profile } from "./database.ts";
import { queue, state, submitMatchWord, concede, pollQueue } from "../src/matches.ts";
import { MatchmakingQueue } from "../src/live.ts";
import { updateRating } from "../src/rating.ts";
import { events, enterEvent, eventRanks } from "../src/events.ts";
import { chat, preferences, moderate } from "../src/chat.ts";
import { words } from "../src/rounds.ts";
import { scoreWord } from "../src/rules.ts";

function post(body: object) {
    return new Request("http://localhost/v1/chat", {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify(body),
    });
}

function seat(db: ReturnType<typeof profile>["db"], id: string, handle: string) {
    db.prepare(
        "INSERT INTO players(id,handle,folded,skeleton,device_hash,created,consent,last_seen) VALUES(?,?,?,?,?,0,'test',0)",
    ).run(id, handle, handle.toLowerCase(), handle.toLowerCase(), id);
}

/** Any scoring word on the shown board. */
function pathOnBoard(game: { board: string[] | null; size: 4 | 5 | 6 }): number[] {
    const board = game.board!;
    for (const word of words) {
        if (!scoreWord(word, game.size)) continue;
        for (let start = 0; start < board.length; start++) {
            const path = walk(word, start, []);
            if (path) return path;
        }
    }
    throw new Error("The board holds no word.");

    function walk(rest: string, at: number, path: number[]): number[] | null {
        if (path.includes(at) || !board[at] || !rest.startsWith(board[at])) return null;
        const next = [...path, at];
        const left = rest.slice(board[at].length);
        if (!left) return next;
        for (let near = 0; near < board.length; near++) {
            const apart = Math.max(
                Math.abs(Math.floor(near / game.size) - Math.floor(at / game.size)),
                Math.abs((near % game.size) - (at % game.size)),
            );
            const found = apart === 1 ? walk(left, near, next) : null;
            if (found) return found;
        }
        return null;
    }
}

describe("two-player games", () => {
    it("matches the published Glicko-2 reference period", () => {
        const r = updateRating({ value: 1500, deviation: 200, volatility: 0.06 }, [
            { opponent: { value: 1400, deviation: 30, volatility: 0.06 }, score: 1 },
            { opponent: { value: 1550, deviation: 100, volatility: 0.06 }, score: 0 },
            { opponent: { value: 1700, deviation: 300, volatility: 0.06 }, score: 0 },
        ]);
        // The paper rounds the normalized mean to four decimal places before converting it back.
        expect((r.value - 1500) / 173.7178).toBeCloseTo(-0.2069, 4);
        expect(r.deviation).toBeCloseTo(151.52, 2);
    });
    it.each(["race", "claim"])("keeps the countdown private and settles %s exactly once", async (format) => {
        const { env, db } = profile();
        try {
            for (const [id, handle] of [
                ["a", "Acorn"],
                ["b", "Beech"],
            ]) {
                db.prepare(
                    "INSERT INTO players(id,handle,folded,skeleton,device_hash,created,consent,last_seen) VALUES(?,?,?,?,?,0,'test',0)",
                ).run(id, handle, handle, handle, id);
            }
            expect((await queue(env, "a", 4, format)).state).toBe("waiting");
            const waiting = await queue(env, "b", 4, format);
            expect(waiting.state).toBe("countdown");
            const id = (waiting as { id: string }).id;
            expect((await state(env, id, "a")).seed).toBeNull();
            db.prepare("UPDATE matches SET seed=?,opens=? WHERE id=?").run(
                "000000000000002a",
                Date.now() - 1000,
                id,
            );
            const first = await submitMatchWord(env, id, "a", [1, 5, 6, 7]);
            expect(first.accepted).toBe(true);
            expect((await submitMatchWord(env, id, "a", [1, 5, 6, 7])).accepted).toBe(false);
            expect((await submitMatchWord(env, id, "b", [1, 5, 6, 7])).accepted).toBe(format === "race");
            const end = await concede(env, id, "b");
            expect(end.state).toBe("finished");
            await state(env, id, "a");
            expect(db.prepare("SELECT COUNT(*) AS n FROM ratings WHERE played=1").get()!.n).toBe(2);
            expect(db.prepare("SELECT value FROM ratings WHERE player='a'").get()!.value).toBeGreaterThan(
                1500,
            );
            expect((await queue(env, "a", 4, format)).state).toBe("waiting");
            expect((await queue(env, "b", 4, format)).state).toBe("waiting");
            db.prepare("UPDATE queue SET joined=joined-60000").run();
            expect((await pollQueue(env, "a")).state).toBe("countdown");
        } finally {
            db.close();
        }
    });
    it("leaves a match unrated when the opponent never opens the board", async () => {
        const { env, db } = profile();
        try {
            seat(db, "a", "Acorn");
            seat(db, "b", "Beech");
            await queue(env, "a", 4, "race");
            const { id } = (await queue(env, "b", 4, "race")) as { id: string };
            db.prepare("UPDATE matches SET opens=opens-5000,ends=ends-5000 WHERE id=?").run(id);
            expect((await submitMatchWord(env, id, "a", pathOnBoard(await state(env, id, "a")))).match.unrated).toBe(
                false,
            );
            db.prepare("UPDATE matches SET ends=? WHERE id=?").run(Date.now() - 1, id);
            const end = await state(env, id, "a");
            expect(end).toMatchObject({ state: "finished", unrated: true });
            expect((await state(env, id, "b")).unrated).toBe(true);
            expect(db.prepare("SELECT COUNT(*) AS n FROM ratings").get()!.n).toBe(0);
        } finally {
            db.close();
        }
    });
    it("does not pair a player whose game stopped asking", async () => {
        const { env, db } = profile();
        try {
            seat(db, "a", "Acorn");
            seat(db, "b", "Beech");
            await queue(env, "a", 4, "race");
            db.prepare("UPDATE queue SET seen=seen-9000 WHERE player='a'").run();
            expect((await queue(env, "b", 4, "race")).state).toBe("waiting");
            // The search is still there when the player comes back.
            expect((await pollQueue(env, "a")).state).toBe("countdown");
        } finally {
            db.close();
        }
    });
    it("answers a bad search without breaking the shared queue", async () => {
        const { env, db } = profile();
        try {
            seat(db, "a", "Acorn");
            let escaped = 0;
            const room = new MatchmakingQueue(
                {
                    blockConcurrencyWhile: (work: () => Promise<unknown>) =>
                        work().catch((error: unknown) => {
                            escaped++;
                            throw error;
                        }),
                } as unknown as DurableObjectState,
                env,
            );
            const ask = (body?: object) =>
                room.fetch(
                    new Request("https://queue.internal/join", {
                        method: body ? "POST" : "GET",
                        headers: { "X-Game-Player": "a", "content-type": "application/json" },
                        body: body && JSON.stringify(body),
                    }),
                );
            expect((await ask({ size: 9, format: "race" })).status).toBe(400);
            expect(escaped).toBe(0);
            expect((await ask({ size: 4, format: "race" })).status).toBe(200);
            expect(((await (await ask()).json()) as { state: string }).state).toBe("waiting");
        } finally {
            db.close();
        }
    });
    it("allows safe phrases, restricts text to opted-in friends and gives each event board one attempt", async () => {
        const { env, db } = profile();
        env.MODERATION_SECRET = crypto.randomUUID();
        try {
            for (const [id, handle] of [
                ["a", "Acorn"],
                ["b", "Beech"],
            ])
                db.prepare(
                    "INSERT INTO players(id,handle,folded,skeleton,device_hash,created,consent,last_seen) VALUES(?,?,?,?,?,0,'test',0)",
                ).run(id, handle, handle.toLowerCase(), handle.toLowerCase(), id);
            db.prepare("INSERT INTO contacts VALUES('a','b','a',1,0)").run();
            expect((await chat(post({ handle: "Beech", phrase: "Good luck!" }), env, "a")).status).toBe(201);
            await expect(chat(post({ handle: "Beech", content: "See you soon" }), env, "a")).rejects.toThrow(
                "Both friends",
            );
            for (const id of ["a", "b"])
                await preferences(post({ allowFriendText: true, ageConfirmed: true }), env, id);
            expect((await chat(post({ handle: "Beech", content: "See you soon" }), env, "a")).status).toBe(
                201,
            );
            await expect(moderate(new Request("http://local/v1/moderation"), env)).rejects.toThrow(
                "Moderator",
            );
            const course = (await (await events(env, "a")).json()) as { id: string; size: number };
            const board = (await (await enterEvent(env, course.id, "a", 1)).json()) as { id: string };
            await expect(enterEvent(env, course.id, "a", 1)).rejects.toThrow("already started");
            db.prepare("UPDATE rounds SET finished=1,points=5,last_ms=900,word_count=1 WHERE id=?").run(
                board.id,
            );
            const standings = (await (await eventRanks(env, course.id)).json()) as {
                entries: { points: number }[];
            };
            expect(standings.entries[0].points).toBe(5);
        } finally {
            db.close();
        }
    });
});
