# Making a release

GitHub Actions makes every release from a tag. Nothing on the release page comes from a personal computer.

1. Set the version in `Directory.Build.props` and describe the changes under that version in
   [CHANGELOG.md](../CHANGELOG.md). When a saved game or the online service of the old version no longer works with the
   new one, raise the minor version before 1.0.0 and the major version after it.
2. If the word list, the rules or the server changed, deploy `server/` first (see [its README](../server/README.md)).
   Ranked play needs the game and the service to have the same word list.
3. Merge to `main` and wait for every check.
4. Tag that commit and push the tag:

   ```bash
   git tag --annotate v0.2.2 --message "Baffleword 0.2.2"
   git push origin v0.2.2
   ```

5. The [release workflow](../.github/workflows/release.yml) checks that the tag matches the version and has notes. It
   builds each download on its own system, starts it to see that it runs, and signs the Windows programs. It installs,
   updates and removes the Windows game once. Then it writes `SHA256SUMS` and the list of components, attests all of it
   and publishes the release.
6. Download one file from the release page, [check it](../SECURITY.md#check-a-download) and start it.

The website links to the newest release, so it needs no change.

A published release and its tag can't be changed. If something is wrong with it, fix the problem and release the next
version. If the workflow fails before it publishes, fix the cause and run it again from the tag.

## The Windows installer

[Inno Setup](https://jrsoftware.org/isinfo.php) makes the installer from
[build/windows/Baffleword.iss](../build/windows/Baffleword.iss). `build/installer.py` has the version of Inno Setup and
its checksum, and downloads it when it's needed. The installer's pictures are cut from the game's title scene by
`tools/art-pipeline/build_installer_art.py`.

The installer contains its uninstaller, so signing takes two rounds: first the game and the bare uninstaller, then the
installer built from them.

`build/test-installer.ps1` installs over an old version, starts the game, updates it, removes it and checks that the
saved game is still there. It uses the real folders of whoever runs it, so it only runs in the workflow. To try a change
to the installer, start the release workflow by hand on your branch. It does everything but sign and publish.

## The Windows signature

The Windows programs, the installer and the uninstaller are signed with [Azure Artifact Signing](https://learn.microsoft.com/azure/artifact-signing/).
The signature names Randy Northrup and has a time stamp, so it stays valid after the certificate ends. Files that
Microsoft or Avalonia signed keep their own signature.

No key or password is stored. Azure trusts GitHub's token for one place only: this repository's `release` environment,
which only `v*` tags can use. The identity behind it can sign with this one certificate and do nothing else. Its two
settings, `AZURE_CLIENT_ID` and `AZURE_TENANT_ID`, are secrets of that environment.

Any step of a job in the `release` environment can sign. So the [signing workflow](../.github/workflows/sign.yml) runs
no code from this repository, and separate jobs without that right build the installer, check every signature and start
the signed game. Keep it that way.

## Build a download yourself

```bash
python build/package.py linux-x64
python build/smoke.py artifacts/release/Baffleword-linux-x64.tar.gz
```

On Windows, make the zip and then the installer:

```powershell
python build/package.py win-x64
python build/installer.py artifacts/release/stage-win-x64/Baffleword
```

The same commit gives the same files, apart from the Windows signatures. A workflow builds the Linux download twice in
different folders and compares them. macOS downloads need a Mac.
