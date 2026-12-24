// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { readFile } from "node:fs/promises";
import { defineConfig } from "vitest/config";

export default defineConfig({
    plugins: [
        {
            name: "worker-dictionary",
            enforce: "pre",
            async load(id) {
                if (id.endsWith("/english.txt"))
                    return "export default " + JSON.stringify(await readFile(id, "utf8"));
            },
        },
    ],
    test: { include: ["test/**/*.test.ts"], environment: "node" },
});
