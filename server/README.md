# Baffleword online

The desktop game contacts this service when a player opens online features. Device identities, confirmed paths, rankings, friend relationships, matches and Word Cup entries live in D1. A Durable Object carries each live match's countdown and score updates. The regular game and the learning presets run offline.

## Local play

Use Node 24 or newer and the .NET 10 SDK. From this directory, run `npm ci` followed by `npm run dev`. This creates local credentials, applies the SQLite migrations and starts the Worker on loopback and its private .NET Arcade verifier on port 8790. Run `npm run play` to launch the desktop game with that service selected. It also starts the two local services if needed. A separately started desktop process can set `BAFFLEWORD_ONLINE_URL=http://127.0.0.1:8787/v1/`. Open **Play → Online play**. Use a second terminal with `npm run play -- --profile player-two` to exercise friends, Race or Claim. Local preview profiles are isolated under the ignored `.local-players/` directory. Each player can choose their public handle and whether to participate.

`npm test` exercises real SQLite transactions, the desktop game's board vectors, path scoring, private sessions, social controls and competition results. `npm run check` checks the Worker types. Regenerate the small dice, moderation and Unicode tables with `python tools/build_data.py` after changing their canonical sources.

## Hosting

The service runs at `api.baffleword.com`, configured in `wrangler.jsonc`: the `baffleword-online` Worker and D1 database, the private `baffleword-replays` bucket, the match and matchmaking Durable Objects, an hourly cleanup, and the Arcade verifier in a container that starts when a ranked Arcade run does and sleeps after ten idle minutes.

Deploy with Docker running and Wrangler signed in:

```bash
npm run deploy
```

That publishes the verifier, applies new migrations and deploys the Worker with its container. Deploy `site/` afterward when both change. The Worker needs three secrets, `AUTH_SECRET`, `MODERATION_SECRET` and `JUDGE_KEY`; they stay in place between deploys. Keep a private copy outside the repository: the ignored `.prod.vars` holds one on the computer that first deployed the service, and `npx wrangler deploy --secrets-file .prod.vars` sets them again. Recovery mail and Turnstile are off until their settings are added.

## Checking a service

With the local service running, run `dotnet test tests/Baffleword.App.RenderTests -c Release --filter FullyQualifiedName~OnlinePlayFlowTests -- xUnit.Explicit=on` from the repository root. This plays a ranked Daily, a shared board, all three Word Cup boards, Claim, Race, Endless and the Weekly Gauntlet with disposable accounts. It checks the scores in the lobby and deletes those accounts afterward. Set `BAFFLEWORD_ONLINE_URL=https://api.baffleword.com/v1/` first to run the same check against the hosted service after a deploy.

## Game records

The server owns each ranked seed, start time and finish receipt. It recomputes accepted words from the original tile positions and the shipped dictionary. Standings use the best score per player, then the time of the final scoring word and submission time. Submitted rounds can be retried with the same paths; the game keeps retrying for a short while after a dropped connection. An online Daily reserves one attempt per UTC day and board size. Its board is not the offline Daily's: the seed is derived from the service's `AUTH_SECRET`, so nobody can work it out ahead of time. Rotating that secret signs everyone out and changes the day's ranked Daily and Word Cup boards, so rotate it between cups, just after 00:00 UTC on a Monday.

Race allows both players to score a word. In Claim, the first accepted trace owns it. A three-second countdown precedes the shared board. Completing or conceding settles both players' ratings once. A match is rated only when both players opened its board: an opponent who never arrives leaves it unrated for both. The Word Cup runs Monday to Monday UTC across three fixed boards.

Quick messages use preset phrases. Free text requires mutual friendship, opt-in by both players and an enabled moderation service. Players can report or block. Retention cleanup removes expired sessions, short-lived rate counters, and thirty-day replays and messages. Account export and deletion are available through the authenticated service.

A moderator works through `/v1/moderation`, with `MODERATION_SECRET` (at least 32 characters) as the bearer token. `GET` lists pending messages, scores and Arcade runs held for review, and open reports. `POST` takes `{ "kind", "id", "decision" }`:

| Kind | Decisions | Effect |
|---|---|---|
| `message` | `approve`, `reject` | Delivers or drops a held message. |
| `score`, `arcade` | `approve`, `reject` | Publishes a held result or keeps it out of the tables. |
| `report` | `resolved` | Closes the report. |
| `player` | `rename` | Replaces an offensive handle with a neutral one and holds the old one. |
| `player` | `suspend`, `restore` | Closes the player's sessions and hides their results, or brings them back. |

Device proofs and rotating refresh tokens are stored on the server as hashes. An access token is signed and expires after fifteen minutes. A refresh token that is used twice closes its session, since a copy is in someone else's hands. A player who thinks their recovery key leaked can replace it in Account; the old key stops working at once. Local development credentials belong in the ignored `.dev.vars` file. For a hosted instance, bind the database, match and matchmaking Durable Objects, private replay bucket and scheduled cleanup. Supply the secret through the host’s secret store. The Arcade verifier accepts only the private service key. A moderated deployment needs a moderator and its separate authorization key. Optional recovery mail uses the sending binding and a verified sender. The local game never sends email during setup.

The board generator follows the desktop PCG32 implementation. Handle normalization uses Unicode 17 data and the project's word-list moderation rules. Rating updates use the published Glicko-2 procedure. [Unicode security mechanisms](https://www.unicode.org/reports/tr39/) · [Glicko-2](https://www.glicko.net/glicko/glicko2.pdf) · [Cloudflare D1](https://developers.cloudflare.com/d1/worker-api/d1-database/) · [Durable Object WebSockets](https://developers.cloudflare.com/durable-objects/best-practices/websockets/)
