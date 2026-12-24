// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import type { Env } from "./http.ts";

interface ExportSection {
    name: string;
    sql: string;
    page: number;
}
const sections: ExportSection[] = [
    {
        name: "account",
        sql: "SELECT rowid AS cursor,id,handle,created,renamed,consent,allow_friend_text FROM players WHERE id=?1",
        page: 100,
    },
    {
        name: "rounds",
        sql: "SELECT rowid AS cursor,id,style,size,seed,board_key,started,finished,points,word_count,last_ms,review,event,stage FROM rounds WHERE player=?1",
        page: 100,
    },
    {
        name: "wordTraces",
        sql: "SELECT t.rowid AS cursor,r.id,t.traces,t.expire_at FROM round_replays t JOIN rounds r ON r.id=t.round_id WHERE r.player=?1",
        page: 2,
    },
    {
        name: "friends",
        sql: "SELECT rowid AS cursor,first_id,second_id,requester,accepted,created FROM contacts WHERE (first_id=?1 OR second_id=?1)",
        page: 100,
    },
    { name: "blocked", sql: "SELECT rowid AS cursor,target FROM blocks WHERE owner=?1", page: 100 },
    {
        name: "reports",
        sql: "SELECT rowid AS cursor,id,subject,reason,evidence,created FROM reports WHERE reporter=?1",
        page: 100,
    },
    {
        name: "ratings",
        sql: "SELECT rowid AS cursor,size,value,deviation,volatility,played FROM ratings WHERE player=?1",
        page: 100,
    },
    {
        name: "matches",
        sql: "SELECT rowid AS cursor,id,size,format,opens,ends,forfeit FROM matches WHERE (a=?1 OR b=?1)",
        page: 100,
    },
    {
        name: "matchWords",
        sql: "SELECT rowid AS cursor,match_id,word,points,at_ms FROM match_words WHERE player=?1",
        page: 100,
    },
    {
        name: "messages",
        sql: "SELECT rowid AS cursor,id,sender,recipient,match_id,phrase,content,state,sent FROM messages WHERE (sender=?1 OR (recipient=?1 AND state='visible'))",
        page: 100,
    },
    {
        name: "arcade",
        sql: "SELECT rowid AS cursor,id,kind,seed,week,started,finished,points,words,elapsed_ms,clears,review FROM arcade_runs WHERE player=?1",
        page: 100,
    },
    {
        name: "arcadeInputs",
        sql: "SELECT c.rowid AS cursor,c.run,c.part,c.content,c.expires FROM arcade_chunks c JOIN arcade_runs a ON a.id=c.run WHERE a.player=?1",
        page: 2,
    },
];

/** Streams ordinary JSON in bounded pages and omits every device proof, email code and bearer credential. */
export function exportFile(env: Env, player: string): Response {
    async function* content() {
        yield '{"exportedAt":' + JSON.stringify(new Date().toISOString());
        for (const part of sections) {
            yield "," + JSON.stringify(part.name) + ":[";
            let after = 0,
                first = true;
            for (;;) {
                const page = await env.DB.prepare(
                    "SELECT * FROM (" + part.sql + ") WHERE cursor>?2 ORDER BY cursor LIMIT ?3",
                )
                    .bind(player, after, part.page)
                    .all<Record<string, unknown>>();
                for (const record of page.results) {
                    after = Number(record.cursor);
                    const { cursor: _cursor, ...row } = record;
                    yield (first ? "" : ",") + JSON.stringify(row);
                    first = false;
                }
                if (page.results.length < part.page) break;
            }
            yield "]";
        }
        yield "}";
    }
    const source = content(),
        encoder = new TextEncoder();
    const stream = new ReadableStream<Uint8Array>({
        async pull(controller) {
            const next = await source.next();
            if (next.done) controller.close();
            else controller.enqueue(encoder.encode(next.value));
        },
        async cancel() {
            await source.return(undefined);
        },
    });
    return new Response(stream, {
        headers: {
            "content-type": "application/json; charset=utf-8",
            "content-disposition": 'attachment; filename="baffleword-online.json"',
            "cache-control": "no-store",
        },
    });
}
