# Contributing

Thanks for helping with Baffleword. Bug reports, fixes, tests and clearer text are all welcome. Everyone taking part
follows the [code of conduct](CODE_OF_CONDUCT.md).

## Find something to do

Issues labeled [good first issue](https://github.com/RandyNorthrup/baffleword/labels/good%20first%20issue) are small and
explained well enough to start without knowing the code. [ROADMAP.md](ROADMAP.md) lists what is wanted and what isn't.
For anything larger than a fix, open an issue first, so you don't write something the game can't take.

## Set up

You need:

- the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (the lowest version is in `global.json`)
- Node 24 or newer for the online service in `server/`
- Python 3.12 or newer for the scripts in `tools/` and `build/`

```bash
git clone https://github.com/RandyNorthrup/baffleword.git
cd baffleword
dotnet build
dotnet run --project src/Baffleword.App
```

Set `BAFFLEWORD_PROFILE_DIR` to an empty folder's full path to keep a development build away from your own saved game.

## Run the checks

```bash
dotnet format --verify-no-changes --severity warn
dotnet build --configuration Release
dotnet test tests/Baffleword.Core.Tests --configuration Release
```

`dotnet test` without a project runs everything. That includes the render tests, which draw every screen in every look
and take more than an hour on one machine. Run the ones for the screen you changed with `--filter`, and let CI do the rest.

For the online service:

```bash
cd server
npm ci
npm run check
npm test
```

For the scripts and the data they build:

```bash
python -m pip install --require-hashes -r tools/requirements-dev.txt
python -m pytest tools build
python tools/wordlist/build_wordlist.py --check
python tools/audio/pack_audio.py --check
```

CI runs all of this on Windows, macOS and Linux, and also scans for secrets, vulnerable dependencies and risky code.

## What a change needs

1. **Tests.** New behavior and bug fixes come with a test that fails without the change. Test what the player or caller
   sees, not how the code is written.
2. **No warnings.** The compiler and analyzers treat warnings as errors. Fix the cause; don't suppress a rule without
   saying why in the pull request.
3. **Coverage.** Unit tests keep covering the share of the code that CI asks for.
4. **Accessible screens.** A new control works from the keyboard, respects reduced motion, and stays readable in both
   themes at 800 × 600.
5. **Honest text.** Update the README, the in-game help or [CHANGELOG.md](CHANGELOG.md) when your change makes them wrong.
   Write in US English.
6. **License headers.** A new source file starts with the copyright and license lines the other files of its type have.
7. **Material you may share.** Say where any new art, sound or font comes from and add it to the credits files. Only
   licenses that allow redistribution in a free game are accepted.

Code style is set by `.editorconfig`, StyleCop, Sonar and the .NET analyzers, and by TypeScript's strict mode.
`dotnet format` fixes most C# style by itself.

## Sign off your commits

Contributions are accepted under the [MIT license](LICENSE). Add a sign-off to each commit to certify that you may
contribute it, as the [Developer Certificate of Origin](https://developercertificate.org/) describes:

```bash
git commit --signoff
```

A check on each pull request looks for it. `git rebase --signoff main` adds a missing one.

## Send the pull request

Fork the repository, make one logical change on a branch, and fill in the template. Write the commit subject as an
instruction ("Fix the timer after a pause") and use the body for the reason.

The maintainer reviews every pull request. The review looks at:

- whether the change does what it says and fits the game;
- security: input from the network, files or board codes, and new dependencies or permissions;
- tests that would catch the problem coming back;
- clarity, performance on the drawing path, and accessibility.

Every check has to pass and every review comment has to be settled before a merge. You can expect a first answer within
two weeks.

## Dependencies

Add one only if it earns its place. It needs a license that allows free redistribution, active upkeep and no known
vulnerabilities. Versions are pinned: NuGet and npm by lock files, GitHub Actions by commit, container images by digest.
Dependabot proposes updates. After changing a NuGet package, run `dotnet restore` and commit the changed lock files, and
update [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) if it ships with the game.

## Security problems

Report them privately, as [SECURITY.md](SECURITY.md) explains, not in an issue.
