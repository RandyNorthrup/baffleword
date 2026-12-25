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
   git tag --annotate v0.2.1 --message "Baffleword 0.2.1"
   git push origin v0.2.1
   ```

5. The [release workflow](../.github/workflows/release.yml) checks that the tag matches the version and has notes. It
   builds each download on its own system, starts it to see that it runs, and signs the Windows programs. Then it writes
   `SHA256SUMS` and the list of components, attests all of it and publishes the release.
6. Download one file from the release page, [check it](../SECURITY.md#check-a-download) and start it.

The website links to the newest release, so it needs no change.

A published release and its tag can't be changed. If something is wrong with it, fix the problem and release the next
version. If the workflow fails before it publishes, fix the cause and run it again from the tag.

## The Windows signature

The programs in the Windows download are signed with [Azure Artifact Signing](https://learn.microsoft.com/azure/artifact-signing/).
The signature names Randy Northrup and has a time stamp, so it stays valid after the certificate ends. Files that
Microsoft or Avalonia signed keep their own signature.

No key or password is stored. Azure trusts GitHub's token for one place only: this repository's `release` environment,
which only `v*` tags can use. The identity behind it can sign with this one certificate and do nothing else. Its two
settings, `AZURE_CLIENT_ID` and `AZURE_TENANT_ID`, are secrets of that environment.

Any step of a job in the `release` environment can sign. So the signing job runs no code from this repository, and a
separate job without that right checks every signature and starts the signed game. Keep it that way.

## Build a download yourself

```bash
python build/package.py linux-x64
python build/smoke.py artifacts/release/Baffleword-linux-x64.tar.gz
```

The same commit gives the same files, apart from the Windows signature. A workflow builds the Linux download twice in
different folders and compares them. macOS downloads need a Mac.
