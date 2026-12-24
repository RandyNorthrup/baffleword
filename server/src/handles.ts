// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import unicode from "./unicode.json";
import filter from "./moderation.json";
import { ApiError } from "./http.ts";

const fold: Record<string, string> = unicode.fold;
const skeleton: Record<string, string> = unicode.skeleton;
const reserved = new Set([
    "baffleword",
    "admin",
    "administrator",
    "support",
    "moderator",
    "mod",
    "steam",
    "valve",
    "system",
    "staff",
]);
const exact = new Set(filter.exact.map((word) => word.toLowerCase()));
const strong = new Set(filter.strong.map((word) => word.toLowerCase()));
const patterns = filter.patterns.map((source) => new RegExp(source.replace(/^\(\?i\)/, ""), "iu"));

function shapeOf(value: string): string {
    return substitute(substitute(value.normalize("NFD"), skeleton).normalize("NFD"), fold);
}

// The blocked words as they look, so a letter borrowed from another script does not hide one.
const exactShapes = new Set([...exact, ...strong].map(shapeOf));
const strongShapes = new Set([...strong].map(shapeOf));
const reservedShapes = new Set([...reserved].map(shapeOf));

function substitute(value: string, map: Record<string, string>): string {
    return Array.from(value, (letter) => map[letter] ?? letter).join("");
}

/** The keys that find a player by handle. */
export function handleKeys(input: unknown): { handle: string; folded: string; skeleton: string } {
    if (typeof input !== "string" || input.length > 96)
        throw new ApiError(400, "Choose a handle with 3 to 16 letters, digits or underscores.");
    const handle = input.trim().normalize("NFKC");
    if (!/^[\p{L}\p{Nd}_]{3,16}$/u.test(handle))
        throw new ApiError(400, "Use 3 to 16 letters, digits or underscores.");
    return { handle, folded: substitute(handle, fold), skeleton: shapeOf(handle) };
}

/** The keys of a handle a player asks for, refused when it is reserved or reads as a blocked word. */
export function newHandleKeys(input: unknown): { handle: string; folded: string; skeleton: string } {
    const keys = handleKeys(input);
    const parts = keys.folded.split("_").filter(Boolean);
    const joined = parts.join("");
    // Letters of other scripts stand for the Latin letters they imitate; plain letters and digits stay as typed.
    const latin = substitute(
        Array.from(joined.normalize("NFD"), (letter) =>
            letter.charCodeAt(0) < 128 ? letter : (skeleton[letter] ?? letter),
        ).join(""),
        fold,
    );
    if (
        reserved.has(keys.folded) ||
        reserved.has(keys.skeleton) ||
        reservedShapes.has(keys.skeleton) ||
        parts.some((x) => exact.has(x) || strong.has(x) || exactShapes.has(shapeOf(x))) ||
        strong.has(joined) ||
        strongShapes.has(shapeOf(joined)) ||
        patterns.some((p) => p.test(joined) || p.test(latin))
    )
        throw new ApiError(400, "Choose a different public handle.");
    return keys;
}
