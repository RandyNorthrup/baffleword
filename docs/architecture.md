# Architecture

Baffleword is a .NET 10 desktop game with an Avalonia user interface. A small online service checks ranked play, and a
static website has the downloads. All three are built from this repository.

```mermaid
flowchart LR
  subgraph Player's computer
    App[Baffleword.App<br>screens and view models] --> Core[Baffleword.Core<br>rules, boards, Arcade]
    App --> Data[Baffleword.Data<br>SQLite]
    App --> Audio[Baffleword.Audio<br>sound and music]
    App --> Fx[Baffleword.Fx<br>effects and sprites]
    Data --> Core
  end
  subgraph Cloudflare
    Worker[server<br>online service] --> D1[(D1 and R2)]
    Worker --> Judge[ArcadeJudge<br>container]
    Site[site<br>baffleword.com] --> Worker
  end
  App -- "HTTPS, only for online play" --> Worker
  Judge -. "same code" .-> Core
```

## The game

| Project | What it does | May use |
| --- | --- | --- |
| `src/Baffleword.Core` | Boards, dice, dictionary, scoring, Dailies, achievements, Math puzzles and the Arcade simulation. No drawing, files or clock of its own. | Nothing but .NET |
| `src/Baffleword.Data` | Saved games in SQLite: scores, settings, streaks, Arcade progress. Each schema change is a forward-only migration. | Core |
| `src/Baffleword.Audio` | Plays effects and music, with limits, crossfades and ducking. | SoundFlow |
| `src/Baffleword.Fx` | Particles, sprite sheets and board effects, drawn with Skia. | SkiaSharp, Avalonia |
| `src/Baffleword.App` | The program: views, view models, looks, settings, online play. | All of the above |

The screens follow the MVVM pattern. `NavigationService` creates a view model from the service container and the window
shows the view that belongs to it. A view model never touches a control, so most behavior is tested without a window.

Some rules hold everywhere:

- **Boards come from seeds.** `Pcg32` and `BoardGenerator` turn a seed into the same board on every system and in every
  version. Dailies, board codes and ranked rounds depend on it, and golden tests keep it that way.
- **Time is passed in.** Rounds and the Arcade advance by a step they are given. A test can play a whole level in
  milliseconds, and the server can replay a run exactly.
- **Looks are data.** A look is a folder in `Assets/Looks` with its pictures, colors and frame sizes. Render tests check
  the contrast of every look on every screen.
- **Motion can be turned off.** Effects ask for the reduced-motion setting, and flashes are limited for everyone.

### The data the game ships

| Data | Where | Built by |
| --- | --- | --- |
| Word list | `Assets/WordLists/english.txt` | `tools/wordlist/build_wordlist.py`, from a pinned source |
| Words the game won't suggest by itself | `Baffleword.Core/Dictionary/quiet-words.txt` | the same script |
| Pictures and sprite sheets | `Assets/Looks`, `Assets/Sprites`, `Assets/Title` | `tools/art-pipeline` |
| Sounds and music | `Assets/Sounds`, `Assets/Music`, `Assets/Audio/generated.pack` | `tools/audio` |
| Credits | `Assets/Credits/*.json` | by hand, checked by tests |

`--check` on the word list and sound pack scripts confirms that the committed files are what the scripts make.

### On the player's computer

The saved game, settings and logs are in one folder (see [SUPPORT.md](../SUPPORT.md)). `BAFFLEWORD_PROFILE_DIR` points the
game to another folder, and `BAFFLEWORD_ONLINE_URL` to another online service.

## The online service

`server/src` is a Cloudflare Worker in TypeScript. It deals ranked boards, checks every submitted path against the board
and the word list, and keeps standings in a D1 database. A Durable Object runs each live match, so both players see one
clock.

An Arcade score can't be checked from a list of words alone. `server/ArcadeJudge` runs `Baffleword.Core` in a container
and replays the player's inputs to get the score itself. The game and the service must have the same word list and rules,
so both send its hash and the service refuses a mismatch. [server/README.md](../server/README.md) has the interface and
how to run it all locally.

## The website

`site` is a Worker that serves static pages with strict security headers. The account and standings pages read the online
service through a private binding. See [site/README.md](../site/README.md).

## Tests

| Where | What |
| --- | --- |
| `tests/Baffleword.Core.Tests`, `Data.Tests`, `Audio.Tests`, `Fx.Tests`, `App.Tests` | Rules, storage, sound, effects and view models. Minutes in all. |
| `tests/Baffleword.App.RenderTests` | Every screen drawn without a display, in every look: layout, contrast, keyboard focus, frame time. |
| `server/test` | The service's transactions on a real SQLite database. |
| `tools/**/test_*.py` | The scripts that build the art. |
