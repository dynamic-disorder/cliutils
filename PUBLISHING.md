# Publishing DynamicDisorder.CliUtils

How this package reaches nuget.org, and what has to move in step with it.

## Why this exists

This package is not distribution to an audience. It replaced a `ProjectReference` when `CliUtils` became its
own repository on 2026-10-15 (decision D1 in the prototype-k umbrella's
`local_dev/plans/2026-10-15_consolidation-and-multi-repo-plan.md`): a clone of the consumer resolves the
library from a feed instead of reaching into a sibling folder that a fresh clone does not have.

nuget.org was chosen for one property — a clone or CI restores with no credential (D1a, resolved
2026-10-15). Rejected on that ground: GitHub Packages, which needs a personal access token even for a public
package, and a committed `packages/` folder, which puts binaries in git.

The cost accepted with it: a published version is permanent. A bad build can be unlisted but never deleted,
which is why the build-path redaction in `CliUtils.csproj` is not optional and why `0.1.0` sits unlisted
rather than withdrawn.

Re-confirmed 2026-11-21: keep nuget.org while the repositories stay split. If `CliUtils` ever stops being
consumed by another repository, the cheaper answer is to move it back into that consumer and delete this file
and the workflow — not to switch to a private feed, which adds credentials without removing the permanence.

## Package identity

| | |
| :--- | :--- |
| **Package ID** | `DynamicDisorder.CliUtils` |
| **Version** | the `<Version>` element in `CliUtils.csproj`, which the release tag must match — the workflow packs with the tag's version |
| **License** | MIT, declared as `PackageLicenseExpression` and shipped as `LICENSE` |
| **Repository** | <https://github.com/dynamic-disorder/cliutils> |
| **Symbols** | `IncludeSymbols` with `SymbolPackageFormat=snupkg` |
| **Readme** | `README.md`, packed into the package through `PackageReadmeFile` |
| **nuget.org page** | <https://www.nuget.org/packages/DynamicDisorder.CliUtils> |

The ID is prefixed because the unprefixed name is already taken on nuget.org. Never publish or
reference an unprefixed `CliUtils` package — a different package carries that name, and it would be
resolved instead of this one.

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

## One-time setup - API key (only for publishing by hand)

1. A nuget.org account.
2. An API key from <https://www.nuget.org/account/apikeys>:
   - **Scope**: *Push new packages and package versions* — the "new packages" variant is required,
     because the first publish creates the ID rather than adding a version to it
   - **Glob pattern**: `DynamicDisorder.*` covers this package and any later one under the same
     prefix. `DynamicDisorder.CliUtils` is the tightest scope; `*` allows every package on the
     account. Patterns are case-insensitive, and per
     [nuget.org's scoped-key documentation](https://learn.microsoft.com/en-us/nuget/nuget-org/scoped-api-keys)
     a pattern also applies to *new* packages, so an empty match list for an unpublished ID is
     expected rather than a problem
   - The key is displayed once, so copy it immediately, and give it an expiry — nuget.org emails a
     warning ten days before it lapses
3. Keep the key out of this repository: pass it on the command line or read it from a secret store.
   Never commit it, and never put it in a `nuget.config`.

## Release from the command line (API key)

```bash
# On a machine where $HOME is read-only - the agent sandbox on this box - redirect the package
# caches first by sourcing sandbox-env.sh from this repository's local_dev/scripts/.
source local_dev/scripts/sandbox-env.sh

dotnet pack -c Release
```

That writes two artifacts:

```text
bin/Release/DynamicDisorder.CliUtils.<version>.nupkg     the package
bin/Release/DynamicDisorder.CliUtils.<version>.snupkg    symbols, attached to it by nuget.org
```

Push both. The symbols package is what lets a consumer step into this library while debugging:

```bash
dotnet nuget push bin/Release/DynamicDisorder.CliUtils.<version>.nupkg \
  --api-key "$NUGET_API_KEY" --source https://api.nuget.org/v3/index.json
dotnet nuget push bin/Release/DynamicDisorder.CliUtils.<version>.snupkg \
  --api-key "$NUGET_API_KEY" --source https://api.nuget.org/v3/index.json
```

**Re-pack before every push.** A `.nupkg` left in `bin/` carries the metadata it was built with: an
artifact from an earlier build here still declared the previous license, and pushing it would have
published the wrong terms.

## One-time setup - Trusted Publishing (preferred)

Trusted Publishing removes the long-lived secret: the workflow asks GitHub for a short-lived OIDC
token, nuget.org validates it against a policy you register, and returns a temporary API key valid
for **one hour** and usable **once**.

1. nuget.org -> your user name -> **Trusted Publishing** -> add a policy:

   | Field | Value |
   | :--- | :--- |
   | Repository Owner | `dynamic-disorder` |
   | Repository | `cliutils` |
   | Workflow File | `publish.yml` - the file name only, not the `.github/workflows/` path |
   | Environment | optional, and the validation is one-directional: **empty** means the claim is not checked, so a workflow that declares an environment still matches; a **name** must equal the workflow's `environment:` value exactly. An environment is only needed to attach approval rules or a wait timer to publishing |
   | Scope | tick *Push new packages and package versions* - the first publish creates the ID, so the versions-only scope would reject it |
   | Glob pattern | `DynamicDisorder.*` |
   Owner and repository are the names GitHub reports **now**. This account was renamed once, and the
   former login no longer resolves — entering it will produce a policy that can never match the token.

2. Add a repository secret named `NUGET_USER` holding the nuget.org **profile name** - not the email
   address. It is not sensitive; keeping it in a secret avoids editing the workflow if the account
   ever changes.

3. Release by tagging, below. The workflow file has to exist under its registered name, or the
   token will not match the policy.

> A policy on a **private** repository starts as temporarily active for seven days and only becomes
> permanent after the first successful publish. This repository is public, so that does not apply.

## Release from GitHub Actions (preferred)

```bash
git tag v0.1.0
git push origin v0.1.0
```

The workflow packs that commit with the version taken from the tag, exchanges the OIDC token for a
temporary key, and pushes the package and its symbols. Re-running is safe: `--skip-duplicate` turns
an already-published version into a no-op.

## Verify

```bash
# 404 means the ID is not published at all; otherwise a JSON list of the versions served.
curl -s https://api.nuget.org/v3-flatcontainer/dynamicdisorder.cliutils/index.json
```

Expect `{"versions":["0.1.0"]}` after the first successful push. Indexing takes a minute or two, so
check the package page before concluding that a push failed.

Then read the run log; it must show exactly two uploads, and no `Conflict`:

```bash
gh run view --repo dynamic-disorder/cliutils --log | grep -E 'Pushing .*\.(nupkg|snupkg)'
```

Three lines means the nupkg push is uploading the symbols again. `--skip-duplicate` hides that failure as a
single `Conflict`, so the count is the check, not the exit status. The `0.1.2` run, `44925629349`, is the
reference: two lines, one package and one symbol package, both `Created`.

## Versioning, and the one consumer

Exactly one consumer pins this package: the **csv-translations** repository, which uses Central Package
Management. A release therefore needs a matching change there:

```xml
<!-- csv-translations/Directory.Packages.props -->
<PackageVersion Include="DynamicDisorder.CliUtils" Version="0.1.2" />
```

Bump that in the same breath as the release, or the consumer keeps restoring the previous version. The
umbrella carried this consumer until `CsvTranslations` moved to its own repository on 2026-11-13.

Because the consumer resolves this package from nuget.org, a fresh clone of it cannot restore until
the version it pins exists there. That is why the consumer repository is created and pushed only
after the first publish.

## Things that look like shortcuts but are not

- **A local feed in the consumer** — a `nuget.config` pointing at a folder of `.nupkg` files makes a
  clone build early and then rots, hiding the real dependency on nuget.org.
- **Committing the artifacts** — `*.nupkg` and `*.snupkg` are git-ignored on purpose, as are `bin/`
  and `obj/`.
- **Bumping the version without pushing** — consumers resolve what nuget.org serves, not what this
  working tree has built.
