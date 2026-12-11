# AGENTS.md

Single source of truth for contributors and coding agents. Other files link here instead of
repeating it.

## Repository layout

```
src/            Fluxer.Sdk.Core (exists); .Rest, .Gateway, Fluxer.Sdk, .Hosting (planned)
tests/          One test project per package (Fluxer.Sdk.Core.Tests exists)
tools/          Fluxer.Sdk.Generator (planned)
specs/          Committed OpenAPI and gateway catalogs (planned)
samples/        Sample bots, also the docs snippet source (planned)
docs/           DocFX site (articles, api), specs and plans under docs/superpowers
scripts/        Helper scripts (coverage.sh)
.github/        Workflows, issue and PR templates, dependabot, CODEOWNERS
root            Fluxer.Sdk.slnx, global.json, Directory.Build.props, Directory.Packages.props,
                .editorconfig, nuget.config
```

Design: `docs/superpowers/specs/2026-12-11-fluxer-sdk-design.md`.
Architecture decisions: [docs/adr/README.md](docs/adr/README.md).

## Commands

Run from the repository root. These mirror `.github/workflows/ci.yml`.

| Task | Command |
|---|---|
| Check formatting | `dotnet format --verify-no-changes` |
| Apply formatting | `dotnet format` |
| Build | `dotnet build -c Release` |
| Test | `dotnet test -c Release --no-build --coverage --coverage-output-format cobertura` |
| Coverage gate | `bash scripts/coverage.sh` |
| Pack | `dotnet pack -c Release --no-build -o artifacts/packages` |
| Restore tools | `dotnet tool restore` |
| Build docs | `dotnet docfx docs/docfx.json` |

The coverage gate requires 85% line coverage over `src/`, excluding `*.g.cs`. Run it after the
test command. The docs build must finish with zero warnings.

## Coding standards

- Target `net10.0` only. `Nullable` enabled, warnings are errors, `AnalysisLevel` is
  `latest-recommended`, code style is enforced in the build.
- File-scoped namespaces. Types are `sealed` unless designed for inheritance.
- Async methods end in `Async` and take `CancellationToken` last. Use `ConfigureAwait(false)` in
  `src/`. No sync-over-async.
- Every `src/` project is AOT and trim compatible. Avoid reflection-based serialization.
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
