# AGENTS.md

Single source of truth for contributors and coding agents. Other files link here instead of
repeating it.

## Repository layout

```
src/            All code: Fluxer.Sdk.slnx, src/Directory.Build.props, and every project
                Fluxer.Sdk.Core, Fluxer.Sdk.Core.Tests (exist)
                Fluxer.Sdk.Rest, .Gateway, Fluxer.Sdk, .Hosting (planned)
                one *.Tests project per package, Fluxer.Sdk.Generator tool, samples
                (*.Samples) and benchmarks (planned)
specs/          Committed OpenAPI and gateway catalogs (planned)
docs/           DocFX site (articles, api), specs and plans under docs/superpowers
scripts/        Helper scripts (coverage.sh)
.github/        Workflows, issue and PR templates, dependabot, CODEOWNERS
root            Repo-wide config only: global.json, Directory.Build.props,
                Directory.Packages.props, .editorconfig, nuget.config, .config/dotnet-tools.json
```

Projects named `*.Tests` are test projects (not packable, xUnit and Shouldly referenced);
`src/Directory.Build.props` switches on that suffix via `IsTestProject`. All other projects under
`src/` are libraries and get the packaging, AOT and PublicAPI settings.

Design: `docs/superpowers/specs/2026-12-11-fluxer-sdk-design.md`.
Architecture decisions: [docs/adr/README.md](docs/adr/README.md).

## Commands

Run from the repository root. These mirror `.github/workflows/ci.yml`.

| Task | Command |
|---|---|
| Check formatting | `dotnet format src/Fluxer.Sdk.slnx --verify-no-changes` |
| Apply formatting | `dotnet format src/Fluxer.Sdk.slnx` |
| Build | `dotnet build src/Fluxer.Sdk.slnx -c Release` |
| Test | `dotnet test --solution src/Fluxer.Sdk.slnx -c Release --no-build --coverage --coverage-output-format cobertura --results-directory artifacts/test-results` |
| Coverage gate | `bash scripts/coverage.sh` |
| Pack | `dotnet pack src/Fluxer.Sdk.slnx -c Release --no-build -o artifacts/packages` |
| Restore tools | `dotnet tool restore` |
| Build docs | `dotnet docfx docs/docfx.json --warningsAsErrors` |

The coverage gate requires 85% line coverage over library code in `src/`, excluding test projects
(`src/*.Tests`) and `*.g.cs`. Run it after the test command, from the repository root. It reads only `artifacts/test-results/**/*.cobertura.xml`,
so delete `artifacts/test-results` before a local run to avoid merging stale reports. The docs build
fails on any warning, including API metadata warnings.

## Coding standards

- Target `net10.0` only. `Nullable` enabled, warnings are errors, code style is enforced in the
  build. `LangVersion` is pinned to `14.0` and `AnalysisLevel` to `10.0-recommended` so a newer SDK
  never changes the language or adds analyzer errors; raise them together with the target framework.
- File-scoped namespaces. Types are `sealed` unless designed for inheritance.
- Async methods end in `Async` and take `CancellationToken` last. Use `ConfigureAwait(false)` in
  library projects in `src/` (not `*.Tests` or samples). No sync-over-async.
- Every library project in `src/` is AOT and trim compatible. Avoid reflection-based serialization.
- Comments only where intent is not obvious. Every public member has a concise XML doc comment.
- Package versions live only in `Directory.Packages.props`. The single package version is
  `<Version>` in `Directory.Build.props`.

## Testing conventions

- xUnit v3 on Microsoft.Testing.Platform, Shouldly assertions.
- Test names follow `Method_condition_expected`, for example `Parse_invalidInput_throws`.
- One behaviour per test.
- Prefer hand-written fakes (for example a stub `HttpMessageHandler`) over mocking frameworks.
- New hand-written code needs tests; the 85% coverage gate applies.

## Public API tracking

Public API is tracked with the PublicAPI analyzers. Add every new public member to the project's
`PublicAPI.Unshipped.txt`; the build fails with RS0016 otherwise. At release time, move the entries
from `PublicAPI.Unshipped.txt` to `PublicAPI.Shipped.txt` by hand. release-please does not do this.

## Releases

release-please opens release pull requests automatically from Conventional Commits. Do not merge a
release pull request before the first preview milestone is ready. The first release is
`0.1.0-preview.1`, set by `initial-version` in `release-please-config.json` (release-please would
otherwise default a first release to `1.0.0`). After each release:

- add or update `PackageValidationBaselineVersion` so package validation compares against it;
- move the `PublicAPI.Unshipped.txt` entries to `PublicAPI.Shipped.txt`.

release-please uses the `simple` release type, which updates `CHANGELOG.md`, the `<Version>` in
`Directory.Build.props` and a `version.txt` only if one already exists. This repository has none and
does not need one.

The `publish` job runs in the GitHub environment `nuget`. Repository admins must, once:

- create the `nuget` environment and add required reviewers, so every publish needs approval;
- bind the NuGet Trusted Publishing policy to that environment (workflow `release.yml`,
  environment `nuget`).

To re-publish an existing tag, run the Release workflow manually from `main` with the `tag` input
(for example `v0.1.0-preview.1`). The tag must be a version tag that already exists; runs from other
branches are skipped. The docs workflow's `ref` input is only available to `release.yml` calls and
must be a `refs/tags/` ref; a manual docs run builds the selected branch.

## Generated code

Never hand-edit `*.g.cs` files. Change the generator or its inputs and regenerate. Generated files
are excluded from the coverage gate.

## Commits and pull requests

Conventional Commits drive versioning and the CHANGELOG through release-please.

- Types: `feat`, `fix`, `docs`, `refactor`, `test`, `perf`, `build`, `ci`, `chore`.
- Scopes: `core`, `rest`, `gateway`, `client`, `hosting`, `generator`, `api`, `ci`, `docs`.
- Breaking changes use `!` (for example `feat(api)!:`).
- Work on a feature branch and open a pull request against `main`.

## Agent operating rules

These apply to every coding agent and subagent working in this repository.

- Never affect anything outside the scope of the task. Check what a command touches before
  running it.
- No blanket process kills (`taskkill /IM`, `pkill`, `killall`) and no wildcard container removal.
  Stop only processes you started, by PID or name.
- Never stop, restart or modify running production services. Test against read-only endpoints or
  use a mock.
- Edit files only with the Read, Edit and Write tools. Do not edit with `sed -i`, `awk`,
  redirects or heredocs.
- Search with the Grep and Glob tools rather than `grep` or `find` in a shell.
- One purpose per shell command. Do not chain unrelated steps.
- Do not `cd` into the project; use `git -C <path>` for other repositories.
- Prefer simple commands: `git`, `dotnet`, `npm`, `./scripts/*.sh`.
- Pass these rules on explicitly when delegating to subagents.
