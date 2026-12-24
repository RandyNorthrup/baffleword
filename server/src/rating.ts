// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
/** Glicko-2 with one completed match per rating period. */
export interface Rating {
    value: number;
    deviation: number;
    volatility: number;
}
export const startingRating: Rating = { value: 1500, deviation: 350, volatility: 0.06 };
const SCALE = 173.7178;
const TAU = 0.5;
export function updateRating(player: Rating, results: { opponent: Rating; score: number }[]): Rating {
    const mu = (player.value - 1500) / SCALE;
    const phi = player.deviation / SCALE;
    if (results.length === 0)
        return { ...player, deviation: Math.min(350, SCALE * Math.hypot(phi, player.volatility)) };
    let information = 0;
    let performance = 0;
    for (const { opponent, score } of results) {
        const g = 1 / Math.sqrt(1 + (3 * (opponent.deviation / SCALE) ** 2) / Math.PI ** 2);
        const expected = 1 / (1 + Math.exp(-g * (mu - (opponent.value - 1500) / SCALE)));
        information += g * g * expected * (1 - expected);
        performance += g * (score - expected);
    }
    const variance = 1 / information;
    const delta = variance * performance;
    const a = Math.log(player.volatility ** 2);
    const f = (x: number) => {
        const ex = Math.exp(x);
        const d = phi * phi + variance + ex;
        return (ex * (delta * delta - d)) / (2 * d * d) - (x - a) / (TAU * TAU);
    };
    let lo = a;
    let hi = a - TAU;
    if (delta * delta > phi * phi + variance) hi = Math.log(delta * delta - phi * phi - variance);
    else while (f(hi) < 0) hi -= TAU;
    let flo = f(lo),
        fhi = f(hi);
    for (let i = 0; i < 100 && Math.abs(hi - lo) > 0.000001; i++) {
        const next = lo + ((lo - hi) * flo) / (fhi - flo);
        const fn = f(next);
        if (fn * fhi <= 0) {
            lo = hi;
            flo = fhi;
        } else flo /= 2;
        hi = next;
        fhi = fn;
    }
    const volatility = Math.exp(lo / 2);
    const nextPhi = 1 / Math.sqrt(1 / (phi * phi + volatility * volatility) + information);
    return {
        value: 1500 + SCALE * (mu + nextPhi * nextPhi * performance),
        deviation: SCALE * nextPhi,
        volatility,
    };
}
