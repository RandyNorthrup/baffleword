// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
import { randomBytes } from "node:crypto";
import { appendFile, readFile, writeFile } from "node:fs/promises";
import { resolve } from "node:path";
import { spawn } from "node:child_process";
import { fileURLToPath } from "node:url";
import { setTimeout as delay } from "node:timers/promises";
import { startJudge } from "./judge.mjs";

const directory = fileURLToPath(new URL("..", import.meta.url));
const cli = fileURLToPath(new URL("../node_modules/wrangler/bin/wrangler.js", import.meta.url));
const project = fileURLToPath(new URL("../../src/Baffleword.App/Baffleword.App.csproj", import.meta.url));
const endpoint = "http://127.0.0.1:8787/v1/";
const wantsGame = process.argv.includes("--play");
const localEnv = { ...process.env, WRANGLER_SEND_METRICS: "false" };

function completed(child) {
    return new Promise((resolve, reject) => {
        child.once("error", reject);
        child.once("exit", (code) =>
            code === 0 ? resolve() : reject(new Error("Child process exited with " + code)),
        );
    });
}
async function healthy() {
    try {
        const response = await fetch(endpoint + "status", { signal: AbortSignal.timeout(1200) }); // nosemgrep: react-insecure-request
        const result = await response.json();
        return response.ok && result.consent === "online-2026-11" && result.arcade === true;
    } catch {
        return false;
    }
}
function play() {
    const arg = process.argv.indexOf("--profile");
    const profile = arg < 0 ? "player-one" : (process.argv[arg + 1] ?? "");
    if (!/^[A-Za-z0-9-]{1,32}$/.test(profile))
        throw new Error("Use a short profile name containing letters, numbers or dashes.");
    return completed(
        spawn("dotnet", ["run", "--project", project, "-c", "Release", "--no-launch-profile"], {
            cwd: directory,
            stdio: "inherit",
            env: {
                ...process.env,
                BAFFLEWORD_ONLINE_URL: endpoint,
                BAFFLEWORD_PROFILE_DIR: resolve(directory, ".local-players", profile),
            },
        }),
    );
}
async function start() {
    if (await healthy()) {
        const ownedJudge = await startJudge();
        if (wantsGame) {
            try {
                await play();
            } finally {
                ownedJudge?.kill();
            }
        } else console.log("The local game service is already running at " + endpoint);
        return;
    }
    const secrets = new URL("../.dev.vars", import.meta.url);
    try {
        await writeFile(secrets, "", { flag: "wx", mode: 0o600 });
    } catch (error) {
        if (error.code !== "EEXIST") throw error;
    }
    const existing = await readFile(secrets, "utf8");
    for (const key of ["AUTH_SECRET", "MODERATION_SECRET"]) {
        if (!new RegExp("^" + key + "=", "m").test(existing))
            await appendFile(secrets, key + "=" + randomBytes(48).toString("base64url") + "\n");
    }
    const wrangler = (args) =>
        spawn(process.execPath, [cli, ...args, "--config", "wrangler.local.jsonc"], {
            cwd: directory,
            stdio: "inherit",
            env: localEnv,
        });
    await completed(wrangler(["d1", "migrations", "apply", "DB", "--local"]));
    const judge = await startJudge();
    const worker = wrangler(["dev", "--local", "--ip", "127.0.0.1", "--port", "8787"]);
    const stop = () => {
        worker.kill();
        judge?.kill();
    };
    process.once("SIGINT", stop);
    process.once("SIGTERM", stop);
    try {
        if (wantsGame) {
            for (let attempt = 0; attempt < 60 && !(await healthy()); attempt++) await delay(500);
            if (!(await healthy())) throw new Error("The local game service did not become ready.");
            await play();
        } else await completed(worker);
    } finally {
        stop();
    }
}
await start();
