// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
const key = location.hash.slice(1);
history.replaceState(null, "", location.pathname);
if (/^[A-Za-z0-9_-]{43}$/.test(key)) {
    const field = document.querySelector("#code");
    field.value = key;
    document.querySelector("#recovery").hidden = false;
    document.querySelector("#copy").addEventListener("click", async () => {
        try {
            await navigator.clipboard.writeText(key);
            document.querySelector("#result").textContent = "Code copied.";
        } catch {
            field.select();
            document.querySelector("#result").textContent = "Select and copy the displayed code.";
        }
    });
}
