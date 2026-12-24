// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
export interface Env {
    DB: D1Database;
    REPLAYS?: R2Bucket;
    AUTH_SECRET: string;
    MODERATION_SECRET?: string;
    TURNSTILE_SECRET?: string;
    TURNSTILE_SITE_KEY?: string;
    WEB_HOST?: string;
    EMAIL_FROM?: string;
    JUDGE_KEY?: string;
    JUDGE_URL?: string;
    ARCADE_JUDGE?: Fetcher;
    JUDGE?: DurableObjectNamespace;
    EMAIL?: { send(message: { from: string; to: string; subject: string; text: string }): Promise<unknown> };
    ROOMS?: DurableObjectNamespace;
    QUEUE?: DurableObjectNamespace;
}

export class ApiError extends Error {
    readonly status: number;
    constructor(status: number, message: string) {
        super(message);
        this.status = status;
    }
}

export function respond(data: unknown, status = 200): Response {
    return Response.json(data, {
        status,
        headers: { "cache-control": "no-store", "x-content-type-options": "nosniff" },
    });
}

export async function readBody(request: Request, maximum = 240_000): Promise<Record<string, unknown>> {
    if (!(request.headers.get("content-type") ?? "").startsWith("application/json"))
        throw new ApiError(415, "Send a JSON request.");
    if (Number(request.headers.get("content-length")) > maximum)
        throw new ApiError(413, "That submission is too large.");
    if (!request.body) throw new ApiError(400, "The request is empty.");
    const reader = request.body.getReader();
    const decoder = new TextDecoder("utf-8", { fatal: true, ignoreBOM: false });
    let bytes = 0;
    let text = "";
    try {
        for (;;) {
            const part = await reader.read();
            if (part.done) break;
            bytes += part.value.byteLength;
            if (bytes > maximum) {
                await reader.cancel();
                throw new ApiError(413, "That submission is too large.");
            }
            text += decoder.decode(part.value, { stream: true });
        }
        const data = JSON.parse(text + decoder.decode());
        if (data === null || Array.isArray(data) || typeof data !== "object") throw new Error();
        return data;
    } catch (error) {
        if (error instanceof ApiError) throw error;
        throw new ApiError(400, "The request could not be read.");
    }
}

export function randomToken(): string {
    return encode(crypto.getRandomValues(new Uint8Array(32)));
}

export function encode(bytes: Uint8Array): string {
    return btoa(String.fromCharCode(...bytes))
        .replaceAll("+", "-")
        .replaceAll("/", "_")
        .replaceAll("=", "");
}

export function decode(value: string): Uint8Array<ArrayBuffer> {
    return Uint8Array.from(atob(value.replaceAll("-", "+").replaceAll("_", "/")), (c) => c.charCodeAt(0));
}

export async function digest(value: string): Promise<string> {
    return encode(new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(value))));
}

export async function signingKey(env: Env): Promise<CryptoKey> {
    if (!env.AUTH_SECRET || env.AUTH_SECRET.length < 32) throw new ApiError(503, "Online play is unavailable.");
    return crypto.subtle.importKey(
        "raw",
        new TextEncoder().encode(env.AUTH_SECRET),
        { name: "HMAC", hash: "SHA-256" },
        false,
        ["sign", "verify"],
    );
}

/** A shared board's seed, private to the service until the board opens for a player. */
export async function rankedSeed(env: Env, board: string, size: number): Promise<bigint> {
    const text = new TextEncoder().encode("ranked-board-v1|" + board + "|" + size);
    const mark = await crypto.subtle.sign("HMAC", await signingKey(env), text);
    return new DataView(mark).getBigUint64(0, true);
}

export async function sign(env: Env, payload: Record<string, unknown>): Promise<string> {
    const text = new TextEncoder().encode(JSON.stringify(payload));
    const signature = await crypto.subtle.sign("HMAC", await signingKey(env), text);
    return encode(text) + "." + encode(new Uint8Array(signature));
}

export async function verify(env: Env, token: string, purpose: string): Promise<Record<string, unknown>> {
    if (token.length > 1200) throw new ApiError(401, "Sign in again.");
    const key = await signingKey(env);
    try {
        const parts = token.split(".");
        if (parts.length !== 2) throw new Error();
        const text = decode(parts[0]);
        if (!(await crypto.subtle.verify("HMAC", key, decode(parts[1]), text))) throw new Error();
        const payload = JSON.parse(new TextDecoder().decode(text));
        if (payload.use !== purpose || !Number.isSafeInteger(payload.exp) || payload.exp <= Date.now())
            throw new Error();
        return payload;
    } catch {
        throw new ApiError(401, "This session has expired. Sign in again.");
    }
}

export function uuidv7(): string {
    const bytes = crypto.getRandomValues(new Uint8Array(16));
    let epoch = BigInt(Date.now());
    for (let i = 5; i >= 0; i--) {
        bytes[i] = Number(epoch & 255n);
        epoch >>= 8n;
    }
    bytes[6] = (bytes[6] & 15) | 112;
    bytes[8] = (bytes[8] & 63) | 128;
    const hex = Array.from(bytes, (b) => b.toString(16).padStart(2, "0")).join("");
    return [hex.slice(0, 8), hex.slice(8, 12), hex.slice(12, 16), hex.slice(16, 20), hex.slice(20)].join("-");
}
