// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { readFileSync } from "node:fs";
import { describe, it, expect } from "vitest";
import { countBoardWords, deal, scoreWord, spelling, reviewRound, type Size } from "../src/rules.ts";
import { words } from "../src/rounds.ts";
import { readCode } from "../src/board-code.ts";

describe("desktop dice and scoring parity", () => {
    const vectors = readFileSync(
        new URL(
            "../../tests/Baffleword.Core.Tests/Services/BoardGeneratorGoldenBoardTests.cs",
            import.meta.url,
        ),
        "utf8",
    );
    const namedSeed = BigInt(vectors.match(/BaffleSeed = (0x[0-9A-F]+)UL/)![1]);
    const sizes = { Standard: 4, BigBoard: 5, SuperBoard: 6 } as const;
    const games = [
        ...vectors.matchAll(
            /\{\s*(0UL|42UL|BaffleSeed),\s*GameMode\.(Standard|BigBoard|SuperBoard),\s*\[([^\]]+)\]\s*\}/g,
        ),
    ];
    it("reads all nine canonical desktop fixtures", () => expect(games).toHaveLength(9));
    it("reads desktop board codes and keeps each display variant in its own standings", () => {
        const plain = readCode("4-0K3M-9X2Q-HT7B-1K");
        expect(plain?.size).toBe(4);
        expect(plain?.variant).toBe("letters");
        expect(readCode("n4-ok3m-9x2q-ht7b-1s")).toEqual({
            ...plain,
            variant: "numbers",
            key: "n-" + plain?.seed,
        });
        expect(readCode("C4-0K3M-9X2Q-HT7B-13")).toEqual({
            ...plain,
            variant: "cipher",
            key: "c-" + plain?.seed,
        });
        expect(readCode("C4-0K3M-9X2Q-HT7B-1K")).toBeNull();
    });
    for (const [, token, mode, rows] of games) {
        it("reproduces " + mode + " seed " + token, () => {
            const seed = token === "BaffleSeed" ? namedSeed : BigInt(token.slice(0, -2));
            const expected = [...rows.matchAll(/"([^"]+)"/g)].map((row) => row[1]).join(" ");
            expect(
                deal(sizes[mode as keyof typeof sizes], seed)
                    .map((face) => face || "#")
                    .join(" "),
            ).toBe(expected);
        });
    }
    it("reads each die once, counts both letters of a digraph and ignores client scores", () => {
        const board = ["QU", "I", "T", "", ...Array(12).fill("A")];
        expect(spelling(board, 4, [0, 1, 2])).toBe("QUIT");
        expect(scoreWord("REPRESENTATIVE", 6)).toBe(28);
        expect(
            reviewRound(
                board,
                4,
                [{ path: [0, 1, 2], elapsedMs: 2500, score: 9999 }],
                3000,
                new Set(["QUIT"]),
            ),
        ).toEqual({ points: 1, words: 1, lastMs: 2500, review: false });
        expect(spelling(board, 4, [0, 1, 0])).toBeNull();
        expect(spelling(board, 4, [0, 15])).toBeNull();
        expect(spelling(board, 4, [1, 2, 3])).toBeNull();
    });

    // Every scoring word of a board with one path each, as a solver would send them.
    function solve(board: string[], size: Size): number[][] {
        const paths: number[][] = [];
        const near = (a: number, b: number) =>
            Math.max(
                Math.abs(Math.floor(a / size) - Math.floor(b / size)),
                Math.abs((a % size) - (b % size)),
            ) === 1;
        const walk = (word: string, path: number[]): number[] | null => {
            const at = path[path.length - 1];
            if (!board[at] || !word.startsWith(board[at])) return null;
            const rest = word.slice(board[at].length);
            if (!rest) return path;
            for (let next = 0; next < board.length; next++) {
                const found = near(at, next) && !path.includes(next) ? walk(rest, [...path, next]) : null;
                if (found) return found;
            }
            return null;
        };
        for (const word of words) {
            if (!scoreWord(word, size)) continue;
            for (let start = 0; start < board.length; start++) {
                const path = walk(word, [start]);
                if (path) {
                    paths.push(path);
                    break;
                }
            }
        }
        return paths;
    }
    it("holds back a solved board and a superhuman pace, and passes a strong human round", () => {
        const board = deal(5, 42n);
        const all = solve(board, 5);
        expect(countBoardWords(board, 5, words)).toBe(all.length);
        expect(all.length).toBeGreaterThan(60);
        const played = (count: number, gap: number) =>
            reviewRound(
                board,
                5,
                all.slice(0, count).map((path, i) => ({ path, elapsedMs: (i + 1) * gap })),
                240_000,
                words,
            )!.review;
        expect(played(Math.min(70, Math.floor(all.length / 2)), 2200)).toBe(false);
        expect(played(20, 351)).toBe(true);
        expect(played(all.length, Math.floor(180_000 / all.length))).toBe(true);
    });
});
