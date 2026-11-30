# CliUtils

A shared .NET 10 class library providing enhanced console output utilities for CLI applications across the repository.

## Features

- **ConsoleColorHelper** — Static helper for colored console output (success/green, error/red, warning/yellow, info/cyan, debug/gray). Includes dedicated methods for displaying translation pairs and file operation results with color-coding.
- **ConsoleHelper** — Backward-compatible wrapper around Spectre.Console's `AnsiConsole`, providing the same color methods with markup escaping.
- **ConsoleLogger** — In-memory log list: `WriteLine` appends a `ConsoleLogEntry` holding the text. It writes nothing to the console and stores no timestamp.
- **RichConsole** — Advanced console rendering using Spectre.Console for rich text formatting.

## Dependencies

- .NET 10.0
- Spectre.Console 0.57.2

## Usage

The library is consumed as the `DynamicDisorder.CliUtils` package from GitHub Packages — there is no
standalone entry point.

```xml
<PackageReference Include="DynamicDisorder.CliUtils" Version="0.1.3" />
```

The feed needs a credential on every restore, public package or not: a classic personal access token with
`read:packages`. The consuming repository keeps it in a `nuget.config` that reads the value from an
environment variable, so no token is ever in a file.

```xml
<packageSources>
  <add key="github" value="https://nuget.pkg.github.com/dynamic-disorder/index.json" />
</packageSources>
<packageSourceCredentials>
  <github>
    <add key="Username" value="%GITHUB_PACKAGES_USER%" />
    <add key="ClearTextPassword" value="%GITHUB_PACKAGES_TOKEN%" />
  </github>
</packageSourceCredentials>
```

`PUBLISHING.md` holds the feed, the release process, and the costs that came with it.

## License

MIT — see [LICENSE](LICENSE).
