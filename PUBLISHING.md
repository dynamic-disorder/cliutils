# Publishing DynamicDisorder.CliUtils

How this package reaches its consumers, and what has to move in step with it.

## Why this exists

This package is not distribution to an audience. It replaced a `ProjectReference` when `CliUtils` became its
own repository on 2026-10-15 (decision D1 in the prototype-k umbrella's
`local_dev/plans/2026-10-15_consolidation-and-multi-repo-plan.md`): a clone of the consumer resolves the
library from a feed instead of reaching into a sibling folder that a fresh clone does not have.

**The feed is GitHub Packages**, at `https://nuget.pkg.github.com/dynamic-disorder/index.json`. Until 2026-11-30
it was nuget.org, chosen for one property only — a clone restored with no credential. That property is gone, so
the choice was re-made on what the pipeline pays instead: the publishing job authenticates with its own
`GITHUB_TOKEN`, so no API key and no trusted-publishing policy exists anywhere, and one feed serves every
project under this owner.

## What the move costs

These are real, and they are why nuget.org was picked in the first place. Read them before changing the feed
again.

| Cost | Detail |
| :--- | :--- |
| **A token on every restore** | GitHub Packages needs an access token to install *public* packages too, so a fresh clone of a consumer no longer restores anonymously |
| **Classic tokens only** | GitHub Packages does not accept fine-grained personal access tokens; the credential is a classic token with `read:packages` |
| **No symbol server** | NuGet symbol publishing belongs to nuget.org. `dotnet pack` still writes the `.snupkg`; the workflow pushes only the `.nupkg` |
| **A version is still permanent** | A pushed version cannot be replaced, only superseded. `--skip-duplicate` makes a re-run a no-op |
| **A first publish is private** | The package's visibility is a setting in the repository's package list; setting it public does **not** remove the restore token |
| **No anonymous fallback** | nuget.org's `0.1.2` cannot be deleted, only unlisted. It stays visible under the old feed |

## Package identity

| | |
| :--- | :--- |
| **Package ID** | `DynamicDisorder.CliUtils` |
| **Version** | the release tag, passed to `dotnet pack` as `-p:Version`; `<Version>` in `CliUtils.csproj` is the working default |
| **License** | MIT, declared as `PackageLicenseExpression` and shipped as `LICENSE` |
| **Repository** | <https://github.com/dynamic-disorder/cliutils> — the nuspec carries it, which is what links the package to this repository |
| **Symbols** | packed as `.snupkg`, not pushed; the server does not exist here |
| **Readme** | `README.md`, packed into the package through `PackageReadmeFile` |
| **Feed page** | the package list of the `dynamic-disorder` account on GitHub |

The ID keeps its prefix. On GitHub Packages the namespace already separates it from any other `CliUtils`, but a
consumer pins the ID and renaming a package is a breaking change for no gain.

## Reproducible build and redacted paths

The assembly must not carry the build machine's layout. Left alone it does: the DLL embeds the
absolute path of its PDB in the CodeView debug record, and the PDB records absolute source paths.
Both ship — the DLL inside the package, the PDB inside the symbols package — so a published release
would disclose the directory structure of whichever machine built it.

`CliUtils.csproj` therefore sets three properties, none of them the SDK default:

| Property | Effect |
| :--- | :--- |
| `Deterministic` | identical inputs produce a byte-identical assembly |
| `ContinuousIntegrationBuild` | deterministic *source* paths, so the PDB records no layout |
| `PathMap` | maps the checkout root to the fixed placeholder `/_/` |

Verify in the packed output before pushing anything. Run in PowerShell, from the repository root:

```powershell
$dll = 'bin\Release\net10.0\CliUtils.dll'
$dllText = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($dll))
if ($dllText -match '_[/\\]obj[/\\]Release') { 'mapped: ok' } else { 'UNMAPPED - do not push' }

$pdb = 'bin\Release\net10.0\CliUtils.pdb'
$pdbText = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($pdb))
foreach ($m in [regex]::Matches($pdbText, '[\x20-\x7E]{8,}')) {
  if ($m.Value -match '[/\\](obj|bin|src)[/\\]' -and $m.Value -notmatch '^_/') { "inspect: $($m.Value)" }
}
```

Expected: `mapped: ok`, and no `inspect:` lines. The CodeView record reads
`/_/obj/Release/net10.0/CliUtils.pdb` — the drive or mount root replaced by `_`.

State on 2026-11: after the three properties were added, a clean rebuild produced a byte-identical
assembly twice (same SHA-256), the CodeView record read `/_/obj/Release/net10.0/CliUtils.pdb`, and a
scan of every entry in both `.nupkg` and `.snupkg` found no absolute path. Re-run the check above
after touching any build property, because losing the mapping is silent.

## Release from GitHub Actions (the only path)

```bash
git tag v0.1.3
git push origin v0.1.3
```

The workflow packs that commit, points NuGet at
`https://nuget.pkg.github.com/dynamic-disorder/index.json` using `GITHUB_TOKEN`, and pushes the `.nupkg`.
There is nothing to register and no secret to add: `permissions: packages: write` is the whole credential.
Re-running is safe — `--skip-duplicate` turns an already-published version into a no-op.

**Bump the version deliberately.** A tag re-pushed over a published version cannot replace it, so a change
that matters gets a new number.

## Publishing by hand (when the workflow is not the answer)

```bash
dotnet pack -c Release
dotnet nuget push bin/Release/DynamicDisorder.CliUtils.<version>.nupkg \
  --source "https://nuget.pkg.github.com/dynamic-disorder/index.json" \
  --api-key "$GITHUB_PACKAGES_TOKEN" --skip-duplicate
```

`$GITHUB_PACKAGES_TOKEN` is a classic token with `write:packages`. Never commit it, never put it in a
`nuget.config`, and never pass it as a `-p:` property where it lands in a build log.

## Verify

The only check that proves the thing a consumer does is a restore. From a clone of **csv-translations**, on a
machine that holds the token:

```bash
cd csv-translations
dotnet restore CsvTranslations.sln
```

Expected: `Restored`, no `NU1301` and no `401`. On a machine without the token the same command fails with a
401 or a `NU1301` naming the feed — that failure is the cost of this choice, not a defect, and
`nuget.config` in that repository says so in a comment.

To see what the feed serves without a restore, with a token in `GH_TOKEN`:

```bash
gh api "/orgs/dynamic-disorder/packages?package_type=nuget" --jq '.[].name'
```

## Versioning, and the one consumer

Exactly one consumer pins this package: the **csv-translations** repository, which uses Central Package
Management. A release therefore needs a matching change there:

```xml
<!-- csv-translations/Directory.Packages.props -->
<PackageVersion Include="DynamicDisorder.CliUtils" Version="0.1.3" />
```

Bump that in the same breath as the release, or the consumer keeps restoring the previous version — and
because the feed needs a credential, a version that exists only on the old feed is worse than a version that
does not exist at all.

## Things that look like shortcuts but are not

- **A local feed in the consumer** — a `nuget.config` pointing at a folder of `.nupkg` files makes a
  clone build early and then rots, hiding the real dependency on the feed.
- **A token in `nuget.config`** — the file is committed. The credential belongs in an environment variable
  (`%GITHUB_PACKAGES_TOKEN%`), which `nuget.config` expands.
- **Committing the artifacts** — `*.nupkg` and `*.snupkg` are git-ignored on purpose, as are `bin/`
  and `obj/`.
- **Bumping the version without pushing** — consumers resolve what the feed serves, not what this
  working tree has built.
- **Pushing the `.snupkg`** — GitHub Packages rejects symbol packages. A consumer cannot step into this
  library from a debugger, and that is the price of the feed.
