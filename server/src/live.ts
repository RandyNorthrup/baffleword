// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { ApiError, respond, readBody, type Env } from "./http.ts";
import { state, submitMatchWord, concede, queue, pollQueue } from "./matches.ts";

interface Seat {
    match: string;
    player: string;
    last: number;
}

export class MatchRoom {
    constructor(
        private readonly ctx: DurableObjectState,
        private readonly env: Env,
    ) {}

    async fetch(request: Request): Promise<Response> {
        try {
            return await this.handle(request);
        } catch (error) {
            if (error instanceof ApiError) return respond({ message: error.message }, error.status);
            throw error;
        }
    }
    private async handle(request: Request): Promise<Response> {
        const match = request.headers.get("X-Game-Match")!,
            player = request.headers.get("X-Game-Player")!;
        const initial = await state(this.env, match, player);
        await this.ctx.storage.put("match", match);
        if (request.headers.get("Upgrade")?.toLowerCase() === "websocket") {
            const pair = new WebSocketPair();
            for (const socket of this.ctx.getWebSockets(player)) socket.close(1000, "Reconnected");
            this.ctx.acceptWebSocket(pair[1], [player]);
            pair[1].serializeAttachment({ match, player, last: 0 } satisfies Seat);
            pair[1].send(JSON.stringify(initial));
            await this.schedule(initial);
            return new Response(null, { status: 101, webSocket: pair[0] });
        }
        const url = new URL(request.url);
        if (request.method === "POST" && url.pathname.endsWith("/word")) {
            const reply = await submitMatchWord(
                this.env,
                match,
                player,
                (await readBody(request, 2048)).path,
            );
            await this.broadcast();
            return respond(reply);
        }
        if (request.method === "POST" && url.pathname.endsWith("/concede")) {
            const reply = await concede(this.env, match, player);
            await this.broadcast();
            return respond(reply);
        }
        if (url.pathname.endsWith("/notify")) await this.broadcast();
        return respond(initial);
    }

    async webSocketMessage(socket: WebSocket, message: string | ArrayBuffer): Promise<void> {
        if (typeof message !== "string" || message.length > 2048) {
            socket.close(1009, "Message too large");
            return;
        }
        const seat = socket.deserializeAttachment() as Seat;
        if (Date.now() - seat.last < 70) return;
        seat.last = Date.now();
        socket.serializeAttachment(seat);
        try {
            const data = JSON.parse(message);
            if (data.type !== "word") return;
            await submitMatchWord(this.env, seat.match, seat.player, data.path);
            await this.broadcast();
        } catch (error) {
            socket.send(
                JSON.stringify({
                    message: error instanceof ApiError ? error.message : "The move could not be read.",
                }),
            );
        }
    }

    async alarm(): Promise<void> {
        await this.broadcast();
    }

    private async broadcast(): Promise<void> {
        const sockets = this.ctx.getWebSockets();
        for (const socket of sockets) {
            const seat = socket.deserializeAttachment() as Seat;
            try {
                const update = await state(this.env, seat.match, seat.player);
                socket.send(JSON.stringify(update));
                await this.schedule(update);
            } catch {
                socket.close(1000, "Match closed");
            }
        }
    }

    private async schedule(game: { state: string; opens: number; ends: number }): Promise<void> {
        const when = game.state === "countdown" ? game.opens : game.state === "playing" ? game.ends : null;
        if (when !== null && (await this.ctx.storage.getAlarm()) !== when)
            await this.ctx.storage.setAlarm(when);
    }
}

export class MatchmakingQueue {
    constructor(
        private readonly ctx: DurableObjectState,
        private readonly env: Env,
    ) {}
    async fetch(request: Request): Promise<Response> {
        try {
            return await this.handle(request);
        } catch (error) {
            if (error instanceof ApiError) return respond({ message: error.message }, error.status);
            throw error;
        }
    }
    private async handle(request: Request): Promise<Response> {
        const player = request.headers.get("X-Game-Player")!;
        if (request.method === "GET") return this.inTurn(() => pollQueue(this.env, player));
        const body = await readBody(request, 1024);
        return this.inTurn(() => queue(this.env, player, body.size, body.format));
    }

    // An error that escapes blockConcurrencyWhile resets the queue for every waiting player, so it is carried out instead.
    private async inTurn(work: () => Promise<unknown>): Promise<Response> {
        const outcome = await this.ctx.blockConcurrencyWhile(async () => {
            try {
                return { value: await work() };
            } catch (error) {
                return { error };
            }
        });
        if ("error" in outcome) throw outcome.error;
        return respond(outcome.value);
    }
}
