// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { DatabaseSync } from "node:sqlite";
import { readFileSync, readdirSync } from "node:fs";
import type { Env } from "../src/http.ts";

class Statement {
    private values: any[] = [];
    constructor(
        private readonly db: DatabaseSync,
        private readonly sql: string,
    ) {}
    bind(...values: any[]): Statement {
        const next = new Statement(this.db, this.sql);
        next.values = values;
        return next;
    }
    async first<T>(column?: string): Promise<T | null> {
        const row = this.db.prepare(this.sql).get(...this.values);
        return (row ? (column ? row[column] : row) : null) as T | null;
    }
    async all() {
        return { results: this.db.prepare(this.sql).all(...this.values) };
    }
    async run() {
        return { meta: this.db.prepare(this.sql).run(...this.values) };
    }
}

export function profile(): { env: Env; db: DatabaseSync } {
    const db = new DatabaseSync(":memory:");
    db.exec("PRAGMA foreign_keys=ON;");
    const directory = new URL("../migrations/", import.meta.url);
    for (const file of readdirSync(directory)
        .filter((name) => name.endsWith(".sql"))
        .sort())
        db.exec(readFileSync(new URL(file, directory), "utf8"));
    const env = {
        AUTH_SECRET: crypto.randomUUID() + crypto.randomUUID(),
        DB: {
            prepare: (sql: string) => new Statement(db, sql),
            async batch(statements: Statement[]) {
                db.exec("BEGIN");
                try {
                    const result = [];
                    for (const stmt of statements) {
                        // The migration fixtures exercise real SQLite constraints and D1's atomic batch semantics.
                        const sql = (stmt as any).sql.trim();
                        result.push(/^(SELECT|WITH)\b/i.test(sql) ? await stmt.all() : await stmt.run());
                    }
                    db.exec("COMMIT");
                    return result;
                } catch (error) {
                    db.exec("ROLLBACK");
                    throw error;
                }
            },
        },
    } as unknown as Env;
    return { env, db };
}
