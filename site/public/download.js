// SPDX-FileCopyrightText: 2025-2026 Randy Northrup
// SPDX-License-Identifier: MIT
// Names the visitor's system on the main button and points it at that download. Without this script, or on a system the
// game doesn't run on, the button leads to the list of downloads.
const agent = navigator.userAgent;
const phone = /Android|iPhone|iPad|Mobile/.test(agent) || (/Macintosh/.test(agent) && navigator.maxTouchPoints > 1);
const system = phone
    ? null
    : /Windows/.test(agent)
      ? "windows"
      : /Macintosh/.test(agent)
        ? "mac"
        : /Linux/.test(agent)
          ? "linux"
          : null;
const names = { windows: "Windows", mac: "Mac", linux: "Linux" };

if (system) {
    const files = document.querySelectorAll(`[data-system="${system}"]`);
    const button = document.getElementById("get");
    button.textContent = `Download for ${names[system]}`;
    for (const file of files) file.classList.add("yours");
    // A browser doesn't say which processor a Mac has, so its owner picks from the list.
    if (files.length === 1) button.href = files[0].querySelector("a").href;
}
