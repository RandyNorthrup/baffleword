<p align="center">
  <img src="docs/assets/app-icon.png" width="112" alt="">
</p>

<h1 align="center">Baffleword</h1>

<p align="center">
  A free word game for Windows, macOS and Linux: letter boards against the clock, number puzzles,
  and an arcade campaign with twelve worlds and their bosses.
</p>

<p align="center">
  <a href="https://github.com/RandyNorthrup/baffleword/actions/workflows/ci.yml"><img src="https://github.com/RandyNorthrup/baffleword/actions/workflows/ci.yml/badge.svg?branch=main" alt="CI"></a>
  <a href="https://github.com/RandyNorthrup/baffleword/actions/workflows/codeql.yml"><img src="https://github.com/RandyNorthrup/baffleword/actions/workflows/codeql.yml/badge.svg?branch=main" alt="CodeQL"></a>
  <a href="https://scorecard.dev/viewer/?uri=github.com/RandyNorthrup/baffleword"><img src="https://api.scorecard.dev/projects/github.com/RandyNorthrup/baffleword/badge" alt="OpenSSF Scorecard"></a>
  <a href="https://www.bestpractices.dev/projects/18689"><img src="https://www.bestpractices.dev/projects/18689/badge" alt="OpenSSF Best Practices"></a>
  <a href="https://github.com/RandyNorthrup/baffleword/releases/latest"><img src="https://img.shields.io/github/v/release/RandyNorthrup/baffleword" alt="Latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/code-MIT-7c3aed.svg" alt="Code: MIT license"></a>
</p>

![A round on the Standard board: the clock and score on the left, the letter board in the middle and the found words on the right](docs/assets/game-standard.webp)

## Download

| System | Download |
| --- | --- |
| Windows 10 and 11 (x64) | [Baffleword-windows-x64-setup.exe](https://github.com/RandyNorthrup/baffleword/releases/latest/download/Baffleword-windows-x64-setup.exe) |
| macOS 14 or later, Apple silicon | [Baffleword-macos-apple-silicon.zip](https://github.com/RandyNorthrup/baffleword/releases/latest/download/Baffleword-macos-apple-silicon.zip) |
| macOS 14 or later, Intel | [Baffleword-macos-intel.zip](https://github.com/RandyNorthrup/baffleword/releases/latest/download/Baffleword-macos-intel.zip) |
| Linux (x64) | [Baffleword-linux-x64.tar.gz](https://github.com/RandyNorthrup/baffleword/releases/latest/download/Baffleword-linux-x64.tar.gz) |

On Windows, run the installer. It needs no administrator, and it updates an older version in place. To play without
installing, take the [zip](https://github.com/RandyNorthrup/baffleword/releases/latest/download/Baffleword-windows-x64.zip)
instead. On macOS and Linux, unpack the download and start **Baffleword**.

There is no account to make and nothing to pay. Your progress is kept in your user profile, so a new version picks it up.

Your system may ask before the first start:

- **Windows:** the installer and the game are signed by Randy Northrup, but Windows can still ask while a version is new. Choose
  **More info**, then **Run anyway**.
- **macOS:** the app isn't signed with a paid Apple certificate. Open it once, then go to **System Settings → Privacy &
  Security** and choose **Open Anyway**.

[How to check a download](SECURITY.md#check-a-download) shows how to confirm that a file is the one GitHub built from
this source.

## What's in it

- **Three boards.** Standard (4 × 4), Big Board (5 × 5), and Super Board (6 × 6 with blocked tiles and two-letter dice).
- **Ways to play.** Tournament rules on the clock, Casual without one, or Custom with your own board, timer and hints.
- **A Daily for each board.** Everyone gets the same letters. Keep a streak and share a result that gives nothing away.
- **Numbers and Cipher.** Play with letters shown as numbers, or hidden behind symbols you work out as you go.
- **Math.** Sum Hunt, Equation Path, Make the Target and Word Sums, with easier presets for children.
- **Arcade.** 132 levels across twelve worlds, each with its own look, hazards, creatures and boss. Boss Rush, a Weekly
  Gauntlet and an endless mode follow.
- **Board codes.** Send a friend a short code and they play the same board.
- **Online play, if you want it.** Ranked rounds, head-to-head matches and a weekly cup. Everything else works offline.
- **196,494 words.** The tournament word list used in North America (NWL2023), every word that fits the boards.
- **Made for comfort.** Light and dark themes, UI size, reduced motion, and full keyboard play.

| | |
| --- | --- |
| ![The title screen: a dragon and a sloth share a letter board at dusk](docs/assets/main-menu.webp) | ![The Play hub with today's Dailies and the ways to play](docs/assets/play-hub.webp) |
| ![A boss fight in the Arcade, with the boss above the board](docs/assets/arcade-boss.webp) | ![The Arcade hub with its world cards](docs/assets/arcade-hub.webp) |
| ![Sum Hunt, with target sums beside the number board](docs/assets/math-sum-hunt.webp) | ![Round results with the score, the longest word and the words found](docs/assets/round-results.webp) |

The pictures show the game with sample data. The rules and scoring are in the game under **How to Play**, and all 213
achievements are listed in [docs/achievements.md](docs/achievements.md).

## Build it yourself

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and Git.

```bash
git clone https://github.com/RandyNorthrup/baffleword.git
cd baffleword
dotnet run --project src/Baffleword.App --configuration Release
```

[CONTRIBUTING.md](CONTRIBUTING.md) covers the tests, the checks and how to send a change.
[docs/architecture.md](docs/architecture.md) explains how the code fits together.

## Help and project pages

- [Get help or report a bug](SUPPORT.md)
- [Report a security problem](SECURITY.md)
- [What's planned](ROADMAP.md) and [what changed](CHANGELOG.md)
- [How the project is run](GOVERNANCE.md)
- [Privacy](https://baffleword.com/privacy/)

## License

The source code is under the [MIT license](LICENSE). The art, sound, music, name and logo aren't: see
[LICENSE-ASSETS.md](LICENSE-ASSETS.md) for what you may do with them. Libraries, fonts and other material by third
parties keep their own licenses, listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Some of the art and sound
was made with AI tools; the game's credits say which.

Baffleword is an independent game. It isn't affiliated with or endorsed by the makers of other word games.

If you enjoy it, you can [sponsor the project](https://github.com/sponsors/RandyNorthrup) or
[buy me a coffee](https://www.paypal.com/donate/?hosted_button_id=Q9VC7B42R7K82). Thank you!
