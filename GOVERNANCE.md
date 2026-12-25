# Governance

Baffleword has one maintainer, listed in [MAINTAINERS.md](MAINTAINERS.md). This page says who decides what, and what
protects players from one person's mistakes.

## Roles

| Role | Who | What they do |
| --- | --- | --- |
| Maintainer | Randy Northrup ([@RandyNorthrup](https://github.com/RandyNorthrup)) | Decides on scope and design, reviews and merges changes, answers security reports, publishes releases, runs the website and online service, and enforces the [code of conduct](CODE_OF_CONDUCT.md) |
| Contributor | Anyone who opens an issue or pull request | Follows [CONTRIBUTING.md](CONTRIBUTING.md) and the code of conduct |
| Security reporter | Anyone who finds a vulnerability | Reports it privately, as [SECURITY.md](SECURITY.md) describes |

## How decisions are made

Changes are proposed in public issues and pull requests. The maintainer decides, and writes down the reason when a
proposal is turned down. Security fixes are prepared in a private advisory and published with the fixed release.

## What protects the project

- `main` can't be deleted or force-pushed. A pull request needs every required check to pass and the maintainer's approval.
- The maintainer can bypass that rule, because nobody else can approve their changes. The same checks still run, and a
  failure is fixed before anything else. When there are two maintainers, each change will need the other's approval.
- A release tag can't be moved or deleted, and a published release can't be changed.
- GitHub Actions builds and attests each release from its tag. No release file comes from a personal computer.

## Becoming a co-maintainer

Someone with several merged pull requests and helpful reviews can be invited or can ask in an issue. A co-maintainer gets
write access and sees security reports. Access ends after 12 months without activity; the credit stays.

## If the maintainer isn't available

A person the maintainer trusts holds the maintainer's credentials for an emergency. If the maintainer can't continue, that
person can answer issues, merge changes and publish a release by following [docs/releasing.md](docs/releasing.md). No
release step needs the maintainer's own computer.

The game doesn't need the project's servers. Everything except online play keeps working, including the Daily. The source
builds with the steps in [CONTRIBUTING.md](CONTRIBUTING.md), and [server/README.md](server/README.md) explains how to
host the online service, so anyone can fork the project under its licenses and carry on.

## Versions

Releases follow [Semantic Versioning](https://semver.org/) and are described in [CHANGELOG.md](CHANGELOG.md). Only the
latest release gets fixes.
