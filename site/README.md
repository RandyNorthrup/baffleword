# baffleword.com

The game's website: static pages served by a Cloudflare Worker (`baffleword-site`) on `baffleword.com`.
`www.baffleword.com` redirects there. Mail to `support@` and `press@baffleword.com` is forwarded by Cloudflare Email
Routing.

- `public/`: pages, styles, fonts and pictures. The site shows only the game's finished art and real screenshots.
- `public/download.js`: names the visitor's system on the main download button. The page works without it.
- `src/worker.js`: the redirect, security headers and cache headers.
- `src/score-pages.js`, `src/account-api.js`: the standings and account pages, which read the online service.
- `tools/build_images.py`: makes the pictures from the game's art and the screenshots in `docs/assets`.
- `tools/build_font.py`: compresses the game's fonts for the web.

The download links always lead to the newest GitHub release, so a release needs no change here.

## Run locally

```bash
cd site
npx wrangler dev --port 8791
```

The standings and account pages reach the online service through a private `GAME_API` binding when hosted. To use a local
service, add `--var ONLINE_ORIGIN:http://127.0.0.1:8787`, which takes priority over the binding.

## Deploy

Deploy `server/` first when both changed, then:

```bash
cd site
npx wrangler deploy
```

That uploads `public/` and attaches both domains. DNS and certificates are managed by Cloudflare.

## Bot check

The account page can use Cloudflare Turnstile. Set both of its keys and the expected host name to switch it on.
