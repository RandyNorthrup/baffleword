// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { randomBytes } from "node:crypto";
import { spawn } from "node:child_process";
import { setTimeout as delay } from "node:timers/promises";
import { appendFile, readFile } from "node:fs/promises";
import { fileURLToPath, pathToFileURL } from "node:url";

export async function startJudge() {
    const directory = fileURLToPath(new URL("..", import.meta.url));
    const vars = new URL("../.dev.vars", import.meta.url);
    const existing = await readFile(vars, "utf8");
    let key = existing.match(/^JUDGE_KEY=([A-Za-z0-9_-]+)$/m)?.[1];
    if (!key) {
        key = randomBytes(48).toString("base64url");
        await appendFile(vars, "JUDGE_KEY=" + key + "\n");
    }
    if (!/^JUDGE_URL=/m.test(existing)) await appendFile(vars, "JUDGE_URL=http://127.0.0.1:8790/\n");
    if (!/^MODERATION_SECRET=/m.test(existing))
        await appendFile(vars, "MODERATION_SECRET=" + randomBytes(48).toString("base64url") + "\n");
    async function available() {
        try {
            const result = await fetch("http://127.0.0.1:8790/replay", { // nosemgrep: react-insecure-request
                method: "POST",
                headers: { authorization: key, "content-type": "application/json" },
                body: JSON.stringify({ action: "course", week: "2026-11-23" }),
                signal: AbortSignal.timeout(900),
            });
            return result.ok && (await result.json()).rules === "arcade-replay-1";
        } catch {
            return false;
        }
    }
    if (await available()) return null;
    const build = spawn(
        "dotnet",
        ["build", "ArcadeJudge", "-c", "Release", "--nologo", "--verbosity", "quiet"],
        { cwd: directory, stdio: "inherit" },
    );
    await new Promise((resolve, reject) => {
        build.once("error", reject);
        build.once("exit", (code) =>
            code === 0 ? resolve() : reject(new Error("Arcade verifier build failed")),
        );
    });
    const child = spawn("dotnet", ["ArcadeJudge/bin/Release/net10.0/Baffleword.ArcadeJudge.dll"], {
        cwd: directory,
        stdio: "inherit",
        env: { ...process.env, BAFFLEWORD_JUDGE_KEY: key, ASPNETCORE_URLS: "http://127.0.0.1:8790" },
    });
    process.once("exit", () => child.kill());
    for (let attempt = 0; attempt < 50 && child.exitCode === null; attempt++) {
        if (await available()) return child;
        await delay(200);
    }
    child.kill();
    throw new Error("The private Arcade verifier could not start on loopback port 8790.");
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) await startJudge();
