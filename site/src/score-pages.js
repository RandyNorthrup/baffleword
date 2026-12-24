// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
const boards = new Set(["tournament", "daily", "streak", "endless", "weekly", "seeded"]);
const escape = (value) =>
    String(value ?? "").replace(
        /[&<>"']/g,
        (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c],
    );
const date = (time) => (Number.isFinite(time) ? new Date(time).toISOString().slice(0, 10) : "");

function page(title, content, status = 200) {
    const body = `<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
  <meta name="theme-color" content="#140d08"><title>${escape(title)} · Baffleword</title><link rel="stylesheet" href="/css/site.css"><link rel="icon" href="/favicon.ico"></head>
  <body><a class="skip" href="#main">Skip to content</a><header class="site-header"><div class="wrap"><a class="brand" href="/">Baffleword</a>
  <nav class="nav" aria-label="Main"><a href="/#download">Download</a><a href="/leaderboards/">Standings</a><a href="/support/">Support</a><a href="https://github.com/RandyNorthrup/baffleword">GitHub</a></nav></div></header>
  <main id="main" class="wrap"><article class="panel prose"><h1>${escape(title)}</h1>${content}</article></main>
  <footer class="site-footer"><div class="wrap"><span>© 2025–2026 Randy Northrup</span><nav aria-label="Footer"><a href="/privacy/">Privacy</a><a href="/online-terms/">Online play terms</a></nav></div></footer></body></html>`;
    return new Response(body, {
        status,
        headers: {
            "content-type": "text/html; charset=utf-8",
            "cache-control": status === 200 ? "public, max-age=30" : "no-store",
        },
    });
}

async function data(env, path) {
    const ref = new URL(path, env.ONLINE_ORIGIN || "https://api.baffleword.com");
    const service = env.ONLINE_ORIGIN ? null : env.GAME_API;
    const response = service
        ? await service.fetch(ref)
        : await fetch(ref, { redirect: "manual", signal: AbortSignal.timeout(5000) });
    if (!response.ok) return { status: response.status };
    return { status: 200, body: await response.json() };
}

export async function scorePage(request, env) {
    const url = new URL(request.url);
    const profile = /^\/players\/([^/]+)\/?$/.exec(url.pathname);
    const daily = /^\/daily\/(\d{4}-\d{2}-\d{2})\/?$/.exec(url.pathname);
    if (!profile && !daily && url.pathname !== "/leaderboards/" && url.pathname !== "/leaderboards")
        return null;
    if (!["GET", "HEAD"].includes(request.method))
        return new Response(null, { status: 405, headers: { allow: "GET, HEAD" } });
    try {
        if (profile) {
            const name = decodeURIComponent(profile[1]);
            const result = await data(env, "/v1/public/players/" + encodeURIComponent(name));
            if (result.status === 404)
                return page("Player not found", "<p>This public profile is unavailable.</p>", 404);
            if (result.status !== 200) throw new Error();
            const p = result.body;
            const ratings = p.ratings
                .map(
                    (r) =>
                        `<li>${escape(r.size)} × ${escape(r.size)} · rating ${escape(r.rating)} · ${escape(r.played)} matches</li>`,
                )
                .join("");
            const rows = p.scores
                .map(
                    (r) =>
                        `<tr><td>${escape(r.style)}</td><td>${escape(r.size)} × ${escape(r.size)}</td><td>${escape(r.points)}</td><td>${date(r.finished)}</td></tr>`,
                )
                .join("");
            return page(
                p.handle,
                `<h2>Match ratings</h2>${ratings ? "<ul>" + ratings + "</ul>" : "<p>No rated matches yet.</p>"}<h2>Recent verified scores</h2>${rows ? "<table><thead><tr><th>Game</th><th>Board</th><th>Points</th><th>Date</th></tr></thead><tbody>" + rows + "</tbody></table>" : "<p>No verified scores yet.</p>"}`,
            );
        }
        const style = daily ? "daily" : url.searchParams.get("game") || "tournament";
        const width = Number(url.searchParams.get("size") || 4);
        if (!boards.has(style) || ![4, 5, 6].includes(width))
            return page(
                "Unknown board",
                '<p><a href="/leaderboards/">Choose a standings table.</a></p>',
                400,
            );
        const key = daily?.[1] || new Date().toISOString().slice(0, 10);
        const shared = url.searchParams.get("code") ?? "";
        const codeForm =
            '<form action="/leaderboards/" method="get"><input type="hidden" name="game" value="seeded"><label for="board-code">Shared board code</label><input id="board-code" name="code" maxlength="32" required value="' +
            escape(shared) +
            '"><button type="submit">Show board scores</button></form>';
        if (style === "seeded" && !shared) return page("Board-code standings", codeForm);
        const api =
            style === "endless" || style === "weekly"
                ? "/v1/arcade/standings?kind=" + style
                : style === "seeded"
                  ? "/v1/standings?style=seeded&code=" + encodeURIComponent(shared)
                  : style === "streak"
                    ? "/v1/streaks?size=" + width
                    : "/v1/standings?style=" + style + "&size=" + width + "&key=" + key;
        const result = await data(env, api);
        if (style === "seeded" && result.status === 400) return page("Check the board code", codeForm, 400);
        if (result.status !== 200) throw new Error();
        const nav = [
            ["tournament", "Tournament"],
            ["daily", "Daily"],
            ["streak", "Daily streaks"],
            ["seeded", "Board code"],
            ["endless", "Arcade Endless"],
            ["weekly", "Weekly Gauntlet"],
        ]
            .map(
                ([id, label]) =>
                    `<a ${id === style ? 'aria-current="page" ' : ""}href="/leaderboards/?game=${id}&amp;size=${width}">${label}</a>`,
            )
            .join("");
        const sizes = [4, 5, 6]
            .map(
                (n) =>
                    `<a ${n === width ? 'aria-current="page" ' : ""}href="${daily ? "/daily/" + key + "/" : "/leaderboards/"}?game=${style}&amp;size=${n}">${n} × ${n}</a>`,
            )
            .join("");
        const rows = result.body.entries
            .map(
                (r) =>
                    `<tr><td>${escape(r.rank)}</td><td><a href="/players/${encodeURIComponent(r.handle)}/">${escape(r.handle)}</a></td><td>${escape(r.points)}</td></tr>`,
            )
            .join("");
        return page(
            "Standings",
            `<nav class="score-links" aria-label="Game">${nav}</nav>${style === "seeded" ? codeForm : ""}${["endless", "weekly", "seeded"].includes(style) ? "" : '<nav class="score-links" aria-label="Board width">' + sizes + "</nav>"}
    ${style === "daily" ? "<p>Daily board · " + escape(key) + "</p>" : ""}${rows ? "<table><thead><tr><th>Rank</th><th>Player</th><th>" + (style === "streak" ? "Days" : "Points") + "</th></tr></thead><tbody>" + rows + "</tbody></table>" : "<p>No verified scores in this table yet.</p>"}`,
        );
    } catch {
        return page(
            "Standings unavailable",
            "<p>The online game service could not be reached. Please try again later.</p>",
            503,
        );
    }
}
