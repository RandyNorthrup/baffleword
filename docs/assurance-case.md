# Security assurance case

This page says what Baffleword must protect, who might attack it, and why the protections are enough. It covers the game,
the online service, the website and the way releases are made. [SECURITY.md](../SECURITY.md) explains how to report a
problem.

## What must hold

1. Playing the game can't harm the computer it runs on.
2. The game sends nothing about the player unless they open an online feature.
3. Nobody can act as another online player, or read what is private to them.
4. Ranked results are earned on the board the server dealt.
5. A download from the project's release page is what GitHub built from the tagged source.

## Trust boundaries

| Boundary | What crosses it | Who is not trusted |
| --- | --- | --- |
| Player to game | Clicks, keys, typed board codes, the clipboard when the player pastes | A code written by someone else |
| Disk to game | Saved game, settings, credits, looks | A damaged or edited saved game |
| Service to game | HTTPS and WebSocket answers | A broken or impersonated service, text by other players |
| Game to service | Every request | Everyone: the game's code is public, so a request can come from any program |
| Service to Arcade verifier | Recorded inputs of a run | The inputs, since a player wrote them |
| Contributor to repository | Code, dependencies, build scripts | Everyone but the maintainer |
| Repository to player | Release files | Anyone between GitHub and the player |

## Threats and protections

| Threat | Protection |
| --- | --- |
| A board code, saved game or answer from the service makes the game run code | The game is managed code, and none of its parsers use unsafe code. Codes have a fixed format and a check character. JSON is read into fixed types; nothing is deserialized by type name. SQL uses parameters only. The game loads no plugins or scripts. |
| A link opens something harmful | The game opens only absolute `http` and `https` addresses, and none of them come from other players. |
| A huge or slow answer hangs the game | Answers have a size limit and requests a deadline; play goes on without them. |
| Someone listens in or changes online traffic | Only HTTPS is accepted, with the system's certificate checks. Plain HTTP works for the local computer alone, for development. |
| A stolen saved game gives access to an account | The saved game has no credential. The device key is in Windows' data protection, the macOS keychain or the Linux secret service. |
| A stolen token is used | Access tokens expire after 15 minutes. A refresh token works once; a second use closes the session. The database keeps hashes of keys and tokens, not the values. |
| A leaked recovery key | The player can replace it. The old one stops working at once. |
| Guessing, flooding and spam | Rate limits per address and action, limits on request sizes, and automatic cleanup. |
| A made-up score | The server picks the seed, keeps the time and recalculates each word from its path. It replays Arcade runs with the game's own engine. Unlikely results wait for a moderator. |
| Knowing the online Daily early | Its seed comes from a secret on the server. |
| Harassment | Quick messages are preset. Free text needs friendship and consent on both sides, and goes through moderation. Players can block and report. |
| Script injection on the website | Text is escaped, and the content security policy allows no inline code: only the site's own scripts and, on the account page, Cloudflare's bot check. |
| A malicious change or dependency | Protected branch and tags, review, required checks, CodeQL, secret scanning, dependency review, and versions pinned by lock file, commit or digest. |
| A build is tampered with | GitHub Actions builds from the tag with minimal rights. Every file has a checksum and a signed provenance statement. The Windows programs are signed in a job that runs nothing from the repository. Published releases can't be changed. |

## Design principles

- **Least privilege.** The game runs as the player and never asks for administrator rights. It listens on no port. Each CI
  job starts with read access and gets only what it needs.
- **Fail safe.** A result the server can't verify isn't ranked. A saved game that can't be opened is kept, and the game
  says so instead of starting over.
- **Small attack surface.** No telemetry, advertising, browser engine, plugins or automatic updates.
- **Check on the side you control.** The game checks input for the player's sake. The server checks it again and never
  relies on the game having done so.
- **Standard cryptography only.** TLS from the operating system, and HMAC-SHA-256, SHA-256 and random numbers from the
  platform. The project has no cryptography of its own. The board generator isn't used for secrets.

## Common weaknesses

| Weakness | How it is prevented |
| --- | --- |
| Injection (CWE-79, 78, 89) | Parameters in SQL, arguments as lists instead of shell commands, escaped HTML and a strict content security policy |
| Broken access control (CWE-284, 639) | The player comes from the verified token, never from the request's body; tests try other players' records |
| Unsafe deserialization (CWE-502) | Fixed types only |
| Memory safety (CWE-119, 416) | C#, TypeScript and Python. One small class hands vertices to Skia through pointers. The native libraries, such as Skia and SQLite, are kept up to date |
| Resource exhaustion (CWE-400) | Size limits, deadlines and rate limits |
| Hard-coded or leaked secrets (CWE-798) | Secrets are in the host's secret store; push protection and Gitleaks scan every change |
| Vulnerable components (CWE-1395) | NuGet audit fails the build; Dependabot and dependency review cover all ecosystems |

## What remains

- **The Mac app isn't signed** with an Apple certificate, so macOS can't tell the player who made it. Checksums and
  provenance statements make up for this only for players who check them.
- **One maintainer.** Nobody else reviews the maintainer's own changes. Automated checks, public history and protected
  tags reduce the risk but don't remove it.
- **Help from outside.** A player can still use a solver next to the game. The server sees only unlikely results.
- **No outside audit.** The reviews so far were done by the maintainer with automated tools.

## Reviews

| Date | Scope | Result |
| --- | --- | --- |
| December 2026 | Game, online service, website, release process, before the first open-source release | Maintainer review with static analysis and secret scans. This page records the result. |

Review this page when a trust boundary changes, and at least once a year.
