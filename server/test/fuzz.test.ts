// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import * as fc from "fast-check";
import { describe, expect, it } from "vitest";
import { readCode } from "../src/board-code.ts";
import { handleKeys, newHandleKeys } from "../src/handles.ts";
import { ApiError, decode, encode, readBody, sign, verify, type Env } from "../src/http.ts";
import { deal, reviewRound, scoreWord, spelling, type Size } from "../src/rules.ts";

// Whatever a stranger sends, the service answers with a value or a plain refusal and never with a crash.
const sizes = fc.constantFrom<Size>(4, 5, 6);
const seeds = fc.bigInt({ min: 0n, max: (1n << 64n) - 1n });
const anyText = fc.string({ unit: "binary", maxLength: 120 });
const env = { AUTH_SECRET: "a secret that only this test uses, long enough" } as Env;
const alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

/** A board code as the desktop game writes it, without its dashes. */
function writeCode(size: Size, seed: bigint, variant: string): string {
    let body = variant + size;
    for (let shift = 60n; shift >= 0n; shift -= 5n) body += alphabet[Number((seed >> shift) & 31n)];
    let check = 0;
    for (const letter of body) {
        const next = check << 1;
        check = (next & 32 ? next ^ 37 : next) ^ alphabet.indexOf(letter);
    }
    const last = check << 1;
    return body + alphabet[last & 32 ? last ^ 37 : last];
}

function refusal(run: () => unknown): number | null {
    try {
        run();
        return null;
    } catch (error) {
        if (error instanceof ApiError) return error.status;
        throw error;
    }
}

async function refusalOf(run: Promise<unknown>): Promise<number | null> {
    try {
        await run;
        return null;
    } catch (error) {
        if (error instanceof ApiError) return error.status;
        throw error;
    }
}

describe("board codes", () => {
    const codes = fc.tuple(sizes, seeds, fc.constantFrom("", "N", "C"));
    it("read back every board the game can share", () =>
        fc.assert(
            fc.property(codes, ([size, seed, variant]) => {
                const read = readCode(writeCode(size, seed, variant));
                expect(read?.size).toBe(size);
                expect(BigInt("0x" + read?.seed)).toBe(seed);
            }),
        ));
    it("refuse a code with one character mistyped", () =>
        fc.assert(
            fc.property(codes, fc.nat(12), fc.nat(30), ([size, seed, variant], at, step) => {
                const code = writeCode(size, seed, variant);
                const place = variant.length + 1 + at;
                const wrong = alphabet[(alphabet.indexOf(code[place]) + 1 + step) % 32];
                expect(readCode(code.slice(0, place) + wrong + code.slice(place + 1))).toBeNull();
            }),
        ));
    it("never throw on other text", () =>
        fc.assert(fc.property(anyText, (text) => void readCode(text))));
});

describe("handles", () => {
    it("are accepted with stable keys or refused", () =>
        fc.assert(
            fc.property(fc.oneof(anyText, fc.string({ unit: "grapheme", maxLength: 20 }), fc.anything()), (input) => {
                const status = refusal(() => handleKeys(input));
                if (status !== null) {
                    expect(status).toBe(400);
                    return;
                }
                const keys = handleKeys(input);
                expect(handleKeys(keys.handle)).toEqual(keys);
                expect([null, 400]).toContain(refusal(() => newHandleKeys(input)));
            }),
        ));
});

describe("session tokens", () => {
    const payloads = fc.record({ id: fc.uuid(), use: fc.constant("device"), exp: fc.constant(8_000_000_000_000) });
    it("carry what was signed, only for their purpose, and break when a character changes", () =>
        fc.assert(
            fc.asyncProperty(payloads, fc.nat(), fc.nat(62), async (payload, spot, step) => {
                const digits = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
                const token = await sign(env, payload);
                expect(await verify(env, token, "device")).toEqual(payload);
                expect(await refusalOf(verify(env, token, "web"))).toBe(401);
                // A part's last character holds spare bits, which carry nothing.
                const dot = token.indexOf(".");
                const at = spot % (dot - 1);
                const wrong = digits[(digits.indexOf(token[at]) + 1 + step) % 64];
                expect(await refusalOf(verify(env, token.slice(0, at) + wrong + token.slice(at + 1), "device"))).toBe(
                    401,
                );
            }),
        ));
    it("refuse any other text", () =>
        fc.assert(
            fc.asyncProperty(fc.oneof(anyText, fc.base64String().map((x) => x + "." + x)), async (text) => {
                expect(await refusalOf(verify(env, text, "device"))).toBe(401);
            }),
        ));
    it("encode bytes so they decode to the same bytes", () =>
        fc.assert(
            fc.property(fc.uint8Array(), (bytes) => {
                expect(decode(encode(bytes))).toEqual(bytes);
            }),
        ));
});

describe("request bodies", () => {
    const send = (body: BodyInit) =>
        new Request("https://localhost/", { method: "POST", headers: { "content-type": "application/json" }, body });
    it("are read as an object or refused", () =>
        fc.assert(
            fc.asyncProperty(fc.oneof(fc.uint8Array({ maxLength: 400 }), fc.json(), anyText), async (body) => {
                const status = await refusalOf(readBody(send(body as BodyInit), 300));
                expect([null, 400, 413]).toContain(status);
            }),
        ));
    it("keep every field of a JSON object", () =>
        fc.assert(
            fc.asyncProperty(fc.dictionary(fc.string(), fc.jsonValue()), async (data) => {
                const text = JSON.stringify(data);
                expect(await readBody(send(text))).toEqual(JSON.parse(text));
            }),
        ));
});

describe("submitted rounds", () => {
    const paths = fc.array(fc.integer({ min: -2, max: 40 }), { maxLength: 40 });
    it("spell only touching tiles, each once", () =>
        fc.assert(
            fc.property(sizes, seeds, fc.oneof(paths, fc.anything()), (size, seed, path) => {
                const board = deal(size, seed);
                const word = spelling(board, size, path);
                if (word === null) return;
                const cells = path as number[];
                expect(new Set(cells).size).toBe(cells.length);
                expect(word).toBe(cells.map((cell) => board[cell]).join(""));
            }),
        ));
    it("score what the board spells and never what the player claims", () =>
        fc.assert(
            fc.property(
                sizes,
                seeds,
                fc.array(fc.record({ path: paths, elapsedMs: fc.integer({ min: -5, max: 300_000 }) }), { maxLength: 12 }),
                (size, seed, sent) => {
                    const board = deal(size, seed);
                    const traces = [...sent].sort((a, b) => a.elapsedMs - b.elapsedMs);
                    const spelled = traces.map((trace) => spelling(board, size, trace.path));
                    const known = new Set(spelled.filter((word) => word !== null));
                    const round = reviewRound(board, size, traces, 300_000, known);
                    if (round) expect(round.points).toBe(spelled.reduce((sum, word) => sum + scoreWord(word!, size), 0));
                },
            ),
        ));
    it("never crash on something else", () =>
        fc.assert(
            fc.property(sizes, seeds, fc.oneof(fc.anything(), fc.array(fc.anything())), (size, seed, traces) =>
                void reviewRound(deal(size, seed), size, traces, 180_000, new Set(["WORD"])),
            ),
        ));
});
