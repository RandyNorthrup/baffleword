# Changelog

What changed for players and builders in each release. Versions follow [Semantic Versioning](https://semver.org/).

## 0.2.2 - 2026-12-25

- **A Windows installer.** It puts Baffleword in the Start menu and, if you like, on the desktop. It needs no
  administrator, updates an older version in place, and removes the game from Windows' list of apps without touching
  your saved game. The zip is still there for playing without installing.
- If you still have the installed version 1.5.7 or older, the new installer takes it out and keeps your saved game. Don't
  uninstall the old version yourself, because that deletes the save.

## 0.2.1 - 2026-12-24

- **Signed Windows programs.** Windows can now show that Baffleword comes from Randy Northrup. It can still ask before the
  first start while a version is new.
- The list of components names the game and its version.

## 0.2.0 - 2026-12-24

The first open-source release, and close to a new game. Version numbers start again here, so 0.2.0 is newer than 1.5.7.
Your high scores, achievements and settings from older versions carry over.

### New ways to play

- **Arcade.** Trace words on a board that bursts and refills. A campaign of 132 levels crosses twelve worlds, each with
  its own look, tiles, weather and two-phase boss. Quick words build a combo and start Fever. Endless, Boss Rush and a
  Weekly Gauntlet follow.
- **Creatures, tools and spells.** 22 roaming creatures, 19 tools from the shop, three of them in your loadout, 26
  spell-words, and an illustrated Tileopedia that explains them all.
- **Math.** Sum Hunt, Equation Path, Make the Target and Word Sums, with a Daily and four easy presets for children.
- **Casual and Custom.** Play without a clock and with hints, or pick your own board, timer and shortest word.
- **Dailies.** One board per size for everyone each day, with a streak and a result to share.
- **Numbers and Cipher.** Letters as numbers, or hidden behind symbols that you work out as you find words.
- **Board codes.** A short code gives a friend the same board.
- **Online play, if you want it.** Ranked rounds that the server checks, Race and Claim matches, friends, and a weekly
  three-board Word Cup.

### Better to play

- Every screen has a new look: painted scenes, light and dark themes, and a look of its own for each world and play style.
- New music and sound effects for every mode and boss.
- The game fills the screen at any size, remembers its window, and has a UI size setting for screens far away.
- Everything works from the keyboard. Reduced motion calms the effects, and flashes are limited for everyone.
- Rounds pause by themselves when the game loses the focus.
- Player levels, daily quests, 213 achievements and 27 board styles to earn.
- A short lesson shows how to trace the first time you play. How to Play covers every mode.

### Changed

- **The word list is now the North American tournament list, NWL2023,** with all 196,494 words that fit the boards. The
  game accepts every one of them and lists the ones you missed. Hints and Arcade goals leave slurs and crude words out.
- Boards come from a seed, so a code or a Daily gives the same board on Windows, macOS and Linux.
- Saved games are upgraded step by step. One from a newer version is refused rather than damaged.

### For builders

- The source is open under the MIT license, with separate terms for [art, sound and names](LICENSE-ASSETS.md).
- Downloads for Windows, macOS (Apple silicon and Intel) and Linux are built by GitHub Actions and come with checksums, a
  list of components and a signed statement of where they came from.

### If you installed 1.0.0 to 1.5.7 on Windows

The Windows installer is gone: unpack the download and start the game. **Uninstalling the old version deletes your saved
game,** because the old installer used the same folder. To remove it, copy `%LOCALAPPDATA%\Baffleword\baffleword.db`
somewhere safe first, uninstall, and put the file back in that folder.

## 1.0.0 to 1.5.7 - April and May 2026

The first versions: the Standard, Big and Super boards, high scores, achievements and statistics.
