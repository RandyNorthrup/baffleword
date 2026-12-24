// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import sets from "./dice.json";

export type Size = 4 | 5 | 6;
export type RankedStyle = "tournament" | "daily" | "seeded";
export interface Trace {
    path: number[];
    elapsedMs: number;
}
export interface ReviewedRound {
    points: number;
    words: number;
    lastMs: number;
    review: boolean;
}

export function validSize(value: unknown): value is Size {
    return value === 4 || value === 5 || value === 6;
}

export function durationMs(size: Size): number {
    return size === 6 ? 240_000 : 180_000;
}

export function scoreWord(word: string, size: Size): number {
    const n = word.length;
    if (n < (size === 4 ? 3 : 4)) return 0;
    if (n < 5) return 1;
    if (n === 5) return 2;
    if (n === 6) return 3;
    if (n === 7) return 5;
    return size === 6 && n > 8 ? n * 2 : 11;
}

/** PCG-XSH-RR and the bounded draw use the same stream and rejection rule as the desktop game. */
function diceRandom(seed: bigint): (limit: number) => number {
    const advance = (s: bigint) => BigInt.asUintN(64, s * 6364136223846793005n + 1442695040888963407n);
    let state = advance(BigInt.asUintN(64, advance(0n) + seed));
    return (limit) => {
        const threshold = 0x100000000 % limit;
        for (;;) {
            const prev = state;
            state = advance(state);
            const n = Number(BigInt.asUintN(32, ((prev >> 18n) ^ prev) >> 27n));
            const rotation = Number(prev >> 59n);
            const draw = ((n >>> rotation) | (n << ((32 - rotation) & 31))) >>> 0;
            if (draw >= threshold) return draw % limit;
        }
    };
}

export function deal(size: Size, seed: bigint): string[] {
    const roll = diceRandom(seed);
    const dice = [...sets[String(size) as keyof typeof sets]];
    for (let i = dice.length - 1; i > 0; i--) {
        const j = roll(i + 1);
        [dice[i], dice[j]] = [dice[j], dice[i]];
    }
    return dice.map((die) => die[roll(die.length)]);
}

/** The desktop's public Daily seed. Anyone can compute it, so only the Weekly Gauntlet's shared course uses it here. */
export async function dailySeed(day: string, size: Size): Promise<bigint> {
    const bytes = new TextEncoder().encode("baffleword-daily-v1|" + day + "|" + size + "x" + size);
    const digest = await crypto.subtle.digest("SHA-256", bytes);
    return new DataView(digest).getBigUint64(0, true);
}

/** How many of the dictionary's scoring words this board holds. */
export function countBoardWords(board: string[], size: Size, words: ReadonlySet<string>): number {
    const stock = new Uint8Array(26);
    for (const face of board) for (const letter of face) stock[letter.charCodeAt(0) - 65]++;
    const left = new Uint8Array(26);
    let found = 0;
    for (const word of words) {
        if (word.length > board.length * 2 || !scoreWord(word, size)) continue;
        left.set(stock);
        let possible = true;
        for (let i = 0; possible && i < word.length; i++) {
            const letter = word.charCodeAt(i) - 65;
            possible = letter >= 0 && letter < 26 && left[letter]-- > 0;
        }
        if (possible && board.some((_, start) => tracesFrom(board, size, word, start, 0, 0n))) found++;
    }
    return found;
}

function tracesFrom(board: string[], size: Size, word: string, at: number, used: number, seen: bigint): boolean {
    const face = board[at];
    if (!face || !word.startsWith(face, used)) return false;
    const next = used + face.length;
    if (next === word.length) return true;
    const visited = seen | (1n << BigInt(at));
    const row = Math.floor(at / size),
        column = at % size;
    for (let y = Math.max(0, row - 1); y <= Math.min(size - 1, row + 1); y++)
        for (let x = Math.max(0, column - 1); x <= Math.min(size - 1, column + 1); x++) {
            const near = y * size + x;
            if (!(visited & (1n << BigInt(near))) && tracesFrom(board, size, word, near, next, visited))
                return true;
        }
    return false;
}

export function spelling(board: string[], size: Size, path: unknown): string | null {
    if (!Array.isArray(path) || path.length === 0 || path.length > board.length) return null;
    const seen = new Set<number>();
    let previous: number | undefined;
    let word = "";
    for (const index of path) {
        if (!Number.isInteger(index) || index < 0 || index >= board.length || seen.has(index) || !board[index])
            return null;
        if (previous !== undefined) {
            const row = Math.abs(Math.floor(index / size) - Math.floor(previous / size));
            const column = Math.abs((index % size) - (previous % size));
            if (Math.max(row, column) !== 1) return null;
        }
        seen.add(index);
        previous = index;
        word += board[index];
    }
    return word;
}

// A round no person plays: words faster than a champion traces them, or nearly every word a full board holds.
const FASTEST_WORD_MS = 800;
const PACED_WORDS = 15;
const SOLVED_WORDS = 40;
const SOLVED_SHARE = 0.85;

export function reviewRound(
    board: string[],
    size: Size,
    traces: unknown,
    elapsedMs: number,
    words: ReadonlySet<string>,
): ReviewedRound | null {
    if (!Array.isArray(traces) || traces.length > 3500) return null;
    const accepted = new Set<string>();
    const latest = Math.min(durationMs(size), Math.max(0, elapsedMs));
    let lastMs = 0;
    let points = 0;
    let shortIntervals = 0;
    for (const trace of traces) {
        if (
            !trace ||
            !Number.isInteger(trace.elapsedMs) ||
            trace.elapsedMs < lastMs ||
            trace.elapsedMs > latest
        )
            return null;
        const word = spelling(board, size, trace.path);
        if (!word || !words.has(word) || accepted.has(word)) return null;
        const score = scoreWord(word, size);
        if (!score) return null;
        if (trace.elapsedMs - lastMs < 350) shortIntervals++;
        lastMs = trace.elapsedMs;
        accepted.add(word);
        points += score;
    }
    return {
        points,
        words: accepted.size,
        lastMs,
        review:
            (shortIntervals >= 5 && shortIntervals > accepted.size / 2) ||
            (accepted.size >= PACED_WORDS && accepted.size * FASTEST_WORD_MS > lastMs) ||
            (accepted.size >= SOLVED_WORDS &&
                accepted.size >= SOLVED_SHARE * countBoardWords(board, size, words)),
    };
}
