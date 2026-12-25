# OpenSSF Best Practices evidence

The project has the passing badge: [its entry](https://www.bestpractices.dev/projects/18689) answers every criterion.
This page links each area to where the project meets it, and says plainly where it doesn't.

## Passing

| Area | Evidence |
| --- | --- |
| What it is, how to get it, how to contribute | [README](../README.md), [CONTRIBUTING](../CONTRIBUTING.md), [baffleword.com](https://baffleword.com/) |
| License | [MIT](../LICENSE) for the code, [separate terms](../LICENSE-ASSETS.md) for art, sound and names |
| Documentation | How to Play in the game, [architecture](architecture.md), [online service](../server/README.md) |
| Public history, unique versions, release notes | Git tags, [Semantic Versioning](https://semver.org/), [CHANGELOG](../CHANGELOG.md) |
| Bug and vulnerability reports | [SUPPORT](../SUPPORT.md), [SECURITY](../SECURITY.md) with private reporting and response times |
| Build and tests | One command each; [CI](../.github/workflows/ci.yml) on Windows, macOS and Linux; tests are required for new behavior |
| Warnings | All .NET analyzers, StyleCop and Sonar with warnings as errors; TypeScript in strict mode |
| Secure development | [Assurance case](assurance-case.md); cryptography only from the platform; HTTPS for every download |
| Analysis | CodeQL, Semgrep, Gitleaks, dependency review, NuGet and npm audit and a limit on duplicated code on every change |

## Silver

| Area | Evidence |
| --- | --- |
| Sign-off by contributors | Developer Certificate of Origin, [checked](../tools/ci/check-signoff.sh) on every pull request |
| Governance, roles, code of conduct | [GOVERNANCE](../GOVERNANCE.md), [MAINTAINERS](../MAINTAINERS.md), [CODE_OF_CONDUCT](../CODE_OF_CONDUCT.md) |
| Continuity | A trusted person holds the maintainer's credentials for an emergency, and every release step is [written down](releasing.md); see [GOVERNANCE](../GOVERNANCE.md#if-the-maintainer-isnt-available) |
| Roadmap and architecture | [ROADMAP](../ROADMAP.md), [architecture](architecture.md) |
| Accessibility and translation | Keyboard play, contrast tests, reduced motion, UI size. The game is in English only, because its word list is |
| Dependencies | Listed in lock files and in each release's component list; Dependabot proposes updates |
| Coverage | CI fails below 90% of lines and 80% of branches |
| Signed releases | Each file has a signed provenance statement, the Windows programs are signed, and release tags can't be moved; [how to check](../SECURITY.md#check-a-download) |
| Input checks and hardening | [Assurance case](assurance-case.md) |

## Gold

| Criterion | State |
| --- | --- |
| Copyright and license in each source file | Met |
| Reproducible build | Met for the Linux download: [a workflow](../.github/workflows/reproducible.yml) builds it twice and compares |
| Review rules, small tasks for newcomers | [CONTRIBUTING](../CONTRIBUTING.md) |
| Two-factor sign-in | The maintainer's GitHub account uses it, with codes from an authenticator app |
| Coverage of 90% of statements and 80% of branches | Met: CI fails below 90% of lines and 80% of branches |
| Dynamic analysis | Property-based fuzzing of [what players send to the online service](../server/test/fuzz.test.ts) and of [shared codes, saved setups and ranked runs](../tests/Baffleword.Core.Tests/Fuzzing), render tests, simulations of whole Arcade runs, and .NET's run-time checks |
| Hardened website and downloads | Strict security headers on baffleword.com; GitHub for the source and downloads |
| Two unassociated significant contributors | **Not met.** The project has one |
| Two people who can carry on (bus factor) | **Not met.** Someone else has access for an emergency, but only the maintainer knows the code well |
| Half of all changes reviewed by a second person | **Not met.** Nobody else can review the maintainer's changes |
| Security review by someone else in the last five years | **Not met.** The maintainer reviewed the project with automated tools |

The unmet ones need more people. Help is [welcome](../CONTRIBUTING.md).
