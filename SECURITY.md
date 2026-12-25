# Security policy

## Supported versions

Only the [latest release](https://github.com/RandyNorthrup/baffleword/releases/latest) gets fixes. The online service and
the website always run the newest version.

## Report a vulnerability

Please don't open a public issue.

Use GitHub's [private report](https://github.com/RandyNorthrup/baffleword/security/advisories/new). Only the maintainer can
read it. If you don't use GitHub, write to <support@baffleword.com> with "Security" in the subject, and leave the details
out until you get an answer.

Say which version or address is affected, how to reproduce the problem, and what someone could do with it.

You'll get an answer within 3 days and a status update at least every 7 days after that. The goal is a fix within 30 days
for a serious problem and 90 days for any other. Please keep the report private until the fix is out or 90 days have
passed. The release notes credit you unless you'd rather not be named.

You may test your own copy of the game, a [local copy of the online service](server/README.md#local-play), and your own
accounts on the hosted one. Please don't touch other players' accounts or data, and don't flood the service.

## What counts

- A board code, saved game or answer from the online service that makes the game run code or damage
  files.
- Reading or changing another player's account, messages or results.
- Getting a score into the ranked tables that the server should have refused.
- A leaked credential, or a way to change a release, the website or the online service.

## How the project protects players

The [assurance case](docs/assurance-case.md) has the threat model and the reasons for each protection. In short:

- The game works offline, opens no ports and has no telemetry. It uses HTTPS for online play.
- An online profile has no password. Its key is kept in Windows' data protection, the macOS keychain or the Linux
  secret service, not in the saved game.
- The server checks every ranked score against the board it dealt.
- Every change is scanned for secrets, known vulnerabilities and risky code. Dependencies are pinned.
- Releases are built by GitHub Actions from a protected tag, with checksums, a list of components and a signed statement
  of where they came from. The Windows programs are signed.

## Check a download

Each release has a `SHA256SUMS` file. Compare the line for your download with what your system calculates:

```bash
sha256sum --check --ignore-missing SHA256SUMS        # Linux
shasum -a 256 --check --ignore-missing SHA256SUMS    # macOS
```

```powershell
Get-FileHash .\Baffleword-windows-x64-setup.exe -Algorithm SHA256
```

The [GitHub CLI](https://cli.github.com/) can also confirm that GitHub built the file from this repository's release
workflow:

```bash
gh attestation verify Baffleword-windows-x64-setup.exe --repo RandyNorthrup/baffleword
```

On Windows, the **Digital Signatures** tab in the properties of the installer and of `Baffleword.exe` names Randy
Northrup. PowerShell 7 can check the installer, or every program in the zip, with a script from this repository:

```powershell
./build/check-signatures.ps1 Baffleword-windows-x64-setup.exe
```

The Mac app isn't signed with an Apple certificate, which is why macOS asks before the first start.
