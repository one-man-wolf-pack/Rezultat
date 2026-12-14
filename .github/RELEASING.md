# CI and release operation

Three workflows run here:

- `validate.yml` on every pull request to `main` and every push to `main`: `lint` (`just lint-workflows`),
  `qualify` (`just qualify linux-x64`) and `release-controls` (`just release-controls`), run directly on a Linux
  x64 runner with the SDK from `global.json`. It has read-only repository access and no secrets.
- `release-please.yml` on pushes to `main`: keeps a release pull request that sets `version.txt`, `CHANGELOG.md`
  and the annotated installation versions of the READMEs to the next version, and creates the GitHub release with
  its `vX.Y.Z` tag when that pull request is merged.
- `release.yml` on a published, non-draft, non-prerelease GitHub release: checks the tag, its commit, `main`
  ancestry, `version.txt` and a clean checkout; runs `just check` on that commit; builds the three packages with
  `just release`, qualifies those archives with the release clone's own lanes, attaches them with their records and
  `SHA256SUMS` to the release, then pushes them to nuget.org with Trusted Publishing. A failed step stops the
  `qualify` job, and nothing is attached or pushed. Only archives that the release build recorded and the lanes then
  qualified may be issued; a `.nupkg` left on disk by a pack whose package validation failed is not a candidate.

Packing `Rezultat` and `Rezultat.Testing.Xunit` runs the SDK's package validation against the issued package of
`PackageValidationBaselineVersion` (`src/Directory.Build.props`), which the SDK downloads from nuget.org: a public
member of the baseline that is missing or changed fails the pack. It compares the managed API only; it does not
check behavior, nullable annotations, overload resolution in source or the analyzer, and it does not decide the
version number. `just diamond`, part of `consumers`, also runs the public previous-version diamond: a library
compiled against that issued `Rezultat`, downloaded from nuget.org with the SHA-256 recorded in `scripts/qualify.sh`,
exchanges carriers with one compiled against the candidate. It runs when the candidate version is higher than the
baseline, as on the release pull request; while `version.txt` still equals the baseline it reports
`NOT APPLICABLE` with both versions. The check sits between the same-version case and the mixed restore, so it
belongs to qualification, not to the build: `just release` of a version equal to the baseline still builds and
records its archives, and the `consumers` lane of the release clone then fails on them, before they could be
attached. A lower candidate version fails.
A downloaded baseline with another SHA-256 stops the diamond. Record a new hash for the same version only after
`dotnet nuget verify --all` accepts the download and its other entries equal the qualified archive of that version
(see [Checking a published release](#checking-a-published-release)). Moving the baseline to another version changes
`PackageValidationBaselineVersion` and its hash in `scripts/qualify.sh` in one change.

Release automation (`release-please.yml` and `release.yml`) runs only while the repository variable
`REZULTAT_RELEASE_AUTOMATION_ENABLED` is `true`. Validation always runs. The `canonical` job of `release.yml` refuses
NuGet publication in any repository other than `one-man-wolf-pack/Rezultat`, whatever that variable says.

## Settings the workflows need

| Setting | Value |
| --- | --- |
| GitHub App | The organization's release App installed on this repository with Contents, Pull requests and Issues read/write (release-please labels its pull requests). Its client ID is the variable `RELEASE_PLEASE_APP_CLIENT_ID`, its private key the secret `RELEASE_PLEASE_APP_PRIVATE_KEY`. On the organization's Free plan, organization variables and secrets reach workflows of public repositories only; while a repository is private, set both on the repository itself. The workflow narrows each token to this repository and those three permissions. |
| Actions | "Allow GitHub Actions to create and approve pull requests" is not needed: the App, not `GITHUB_TOKEN`, opens the release pull request. |
| Runners | The Blacksmith App installed on this repository; labels `blacksmith-2vcpu-ubuntu-2404`, `blacksmith-4vcpu-ubuntu-2404`, `blacksmith-8vcpu-ubuntu-2404` (also listed in `.github/actionlint.yaml`). |
| Merge method | Rebase merging, as now; release-please supports it. |
| Required checks on `main` | `lint`, `qualify` and `release-controls` from Validate. Branch protection or a ruleset needs the repository to be public or a paid plan. |
| Environment | `nuget-release`, without required reviewers or wait timers, with the secret `NUGET_USER` set to `zadazorg`: the nuget.org profile name, not an email address or the GitHub organization. |
| NuGet policy | See [NuGet Trusted Publishing policy](#nuget-trusted-publishing-policy). No API key is stored anywhere. |

### NuGet Trusted Publishing policy

Signed in to nuget.org as the profile `zadazorg`, create one Trusted Publishing policy with these fields:

| Field | Value |
| --- | --- |
| Policy package owner | `zadazorg` |
| Publisher | GitHub Actions |
| Owner | `one-man-wolf-pack` |
| Repository | `Rezultat` |
| Workflow file | `release.yml` (file name only) |
| Environment | `nuget-release` |
| Scopes | Push new packages and package versions only; not Unlist and not Stage |
| Packages | Exactly the three package IDs below, each on its own line |

```text
Rezultat
Rezultat.Testing.Xunit
Rezultat.Analyzers
```

nuget.org offers this policy form. The `1.0.0` release was pushed through this policy, which confirmed that
`zadazorg` has the rights the push needs and that the token exchange works. No API key, other NuGet profile or
organization is needed.

A policy created while the repository is private may start as temporarily active for 7 days; it becomes permanent
with its first successful publish, which for this policy was `1.0.0`. Restart the window on nuget.org if a policy
lapses before its first publish.
NuGet.org repository-signs the uploaded packages; no author-signing certificate is needed.

## Commits and release notes

release-please proposes the next version from the commits since the last release: `fix:` a patch, `feat:` a minor,
`!` or a `BREAKING CHANGE:` footer a major. Use `fix:` and `feat:` for fixes and features a consumer of a package
can see: its API, behavior, dependencies or packaged content. Build, test, CI and repository work uses `build:`,
`test:`, `ci:` or `chore:`, and claims no product change. The prefix proposes a version; it does not prove that the
change is compatible. Before merging a release pull request, compare its version with the actual change
(`PublicAPI.*.txt` diffs, package validation, dependency changes) and read the `CHANGELOG.md` entry that becomes the
release notes. Correct a wrong proposal with a commit, such as a missing `BREAKING CHANGE:` footer, not by editing
`version.txt`.

The installation lines of the READMEs listed as `extra-files` in `release-please-config.json` carry release-please
markers (`x-release-please-version` on the line, or `x-release-please-start-version` and `x-release-please-end`
around it), and release-please rewrites the version only there. Release notes, the first stable version, qualified
hosts and other version facts in the READMEs are edited by hand when they change.

## Checking a published release

NuGet.org repository-signs every uploaded package, so a downloaded `.nupkg` differs from the attached one and has
another SHA-256. Keep both hashes, for their different purposes: `SHA256SUMS` and the records name the qualified
outgoing archives, the download hash names what nuget.org serves. As an anonymous consumer with an empty package
cache, restore the three packages of the version from nuget.org only, then:

```sh
dotnet nuget verify --all <downloaded>.nupkg   # the nuget.org repository signature
mkdir out in && unzip -q <attached>.nupkg -d out && unzip -q <downloaded>.nupkg -d in
diff -r out in                                 # only "Only in in: .signature.p7s" may remain
```

Every entry of the downloaded package must equal the attached one byte for byte; the only addition is
`.signature.p7s`. An independent rebuild of the same commit is not expected to give the same ZIP bytes; compare
its entries the same way when needed. Also obtain the symbols and the Source Link sources of `Rezultat` and
`Rezultat.Testing.Xunit`. Metadata or private access alone does not show that anonymous retrieval works.

## First stable release, done, in order

These steps issued `1.0.0` and remain as its record; the settings above stay as they were set.

1. Check the release source on `main`: the accepted API is in `PublicAPI.Shipped.txt` of `Rezultat` and
   `Rezultat.Testing.Xunit` (their `PublicAPI.Unshipped.txt` are empty), the READMEs describe the first stable
   `1.0.0`, and Validate is green. Leave `version.txt` to release-please.
2. Make the repository public, then require the three Validate checks on `main`.
3. Confirm the App and Blacksmith installations, create the environment with `NUGET_USER`, and create the NuGet
   policy with the fields above.
4. Set `REZULTAT_RELEASE_AUTOMATION_ENABLED` to `true`. The next push to `main` (or a re-run of the latest Release
   Please run) opens the release pull request. With no earlier release and an empty `.release-please-manifest.json`,
   it proposes `1.0.0` (`initial-version` in `release-please-config.json`), once; later versions follow the
   commits since the last release (`fix:` patch, `feat:` minor, `!` or `BREAKING CHANGE:` major).
5. Review the release pull request: `version.txt` is `1.0.0`, `CHANGELOG.md` lists the release. Merge it after
   Validate passes on it.
6. Watch Release: `qualify`, `attach`, `canonical` and `publish` must all pass. The GitHub release then holds the
   archives, their records and `SHA256SUMS`, and nuget.org the three packages and two symbol packages.
7. Check the published release as described above.

Later releases need no setup: merge the release pull request after Validate passes on it, watch Release, then
check the published release.

Do not create test releases in this repository; rehearse in a separate private repository whose committed
`RepositoryUrl` names that repository.

## When something fails

Release runs are serialized per tag and never cancelled. A failed `qualify` or `attach` publishes nothing to
nuget.org; fix the source with a new commit and release a new version rather than moving the tag. `attach` never
replaces an existing asset. If `publish` fails part-way, look at what nuget.org actually holds for each package
ID and version before doing anything: a version that is already there cannot be pushed again, and the workflow does
not skip duplicates. Any continuation uses the release assets, whose hashes are in `SHA256SUMS`, never a rebuild.
