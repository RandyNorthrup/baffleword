// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { validSize, type Size } from "./rules.ts";

/** Desktop Crockford digits and the GF(32) check character. */
export function readCode(input: string): { size: Size; seed: string; variant: string; key: string } | null {
    const alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    const compact = input.toUpperCase().replace(/[\s-]/g, "").replaceAll("O", "0").replace(/[IL]/g, "1");
    const first = compact[0],
        variant = first === "N" ? "numbers" : first === "C" ? "cipher" : "letters";
    const prefix = variant === "letters" ? 0 : 1;
    if (compact.length !== 15 + prefix) return null;
    const digits = Array.from(compact, (c) => alphabet.indexOf(c));
    if (digits.some((n) => n < 0) || digits[prefix + 1] >= 16) return null;
    const size = digits[prefix];
    if (!validSize(size)) return null;
    let check = 0,
        seed = 0n;
    for (const digit of digits) {
        const next = check << 1;
        check = (next & 32 ? next ^ 37 : next) ^ digit;
    }
    if (check !== 0) return null;
    for (const digit of digits.slice(prefix + 1, -1)) seed = (seed << 5n) | BigInt(digit);
    const hex = seed.toString(16).padStart(16, "0");
    return { size, seed: hex, variant, key: prefix ? first.toLowerCase() + "-" + hex : hex };
}
