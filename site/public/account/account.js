// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
let access = "";
let widget = null;
const q = (selector) => document.querySelector(selector);
const status = q("#status");
async function api(action, method = "GET", body) {
    const headers = {};
    if (access) headers.authorization = "Bearer " + access;
    if (body) headers["content-type"] = "application/json";
    const result = await fetch("/account/api/" + action, {
        method,
        headers,
        body: body ? JSON.stringify(body) : undefined,
        cache: "no-store",
        credentials: "omit",
        redirect: "error",
    });
    if (!result.ok)
        throw new Error(
            (await result.json().catch(() => ({}))).message || "The online service is unavailable.",
        );
    return result;
}
function run(action) {
    return async (event) => {
        event.preventDefault();
        if (status.getAttribute("aria-busy") === "true") return;
        status.setAttribute("aria-busy", "true");
        status.textContent = "Working…";
        try {
            await action();
        } catch (error) {
            status.textContent = error.message;
        } finally {
            status.setAttribute("aria-busy", "false");
        }
    };
}
q("#signin").addEventListener(
    "submit",
    run(async () => {
        const challenge = widget === null ? undefined : window.turnstile.getResponse(widget);
        try {
            const reply = await api("redeem", "POST", { code: q("#code").value.trim(), challenge });
            access = (await reply.json()).access;
        } finally {
            // A challenge answer works once, so the next attempt needs a new one.
            if (widget !== null) window.turnstile.reset(widget);
        }
        const profile = await (await api("profile")).json();
        q("#code").value = "";
        q("#signin").hidden = true;
        q("#profile").hidden = false;
        q("#handle").textContent = profile.handle;
        status.textContent = "Connected for ten minutes.";
    }),
);
q("#export").addEventListener(
    "click",
    run(async () => {
        const response = await api("export");
        const object = URL.createObjectURL(await response.blob());
        const link = document.createElement("a");
        link.href = object;
        link.download = "Baffleword online profile.json";
        link.click();
        setTimeout(() => URL.revokeObjectURL(object), 30000);
        status.textContent = "Profile downloaded.";
    }),
);
q("#erase").addEventListener(
    "submit",
    run(async () => {
        await api("delete", "DELETE", { confirmHandle: q("#confirm").value });
        access = "";
        q("#profile").hidden = true;
        q("#confirm").value = "";
        status.textContent = "Online profile deleted.";
    }),
);
q("#close").addEventListener("click", () => {
    access = "";
    q("#profile").hidden = true;
    q("#signin").hidden = false;
    status.textContent = "Signed out of account tools.";
});
api("options")
    .then((r) => r.json())
    .then((options) => {
        if (!options.siteKey) return;
        const script = document.createElement("script");
        script.src = "https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit";
        script.async = true;
        script.onload = () => {
            widget = window.turnstile.render("#challenge", { sitekey: options.siteKey });
        };
        document.head.append(script);
    })
    .catch(() => {});
