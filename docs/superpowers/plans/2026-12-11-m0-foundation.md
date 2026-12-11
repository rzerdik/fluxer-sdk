# M0 Foundation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A repository whose build, test, format, pack, docs and release machinery all work, proven
end-to-end by the first real public type (`Snowflake`) in `Fluxer.Sdk.Core`.

**Architecture:** Centralized MSBuild config (`Directory.Build.props` per tree, central package
management), one source project + one test project for now, GitHub Actions workflows written now and
exercised when the remote is connected, DocFX site, release-please for versioning.

**Tech Stack:** .NET 10 SDK (10.0.3xx), C# latest, xUnit v3 on Microsoft.Testing.Platform,
Shouldly, Microsoft.CodeAnalysis.PublicApiAnalyzers, Microsoft.Testing.Extensions.CodeCoverage,
ReportGenerator (local tool), DocFX (local tool), release-please, GitHub Actions.

**Spec:** `docs/superpowers/specs/2026-12-11-fluxer-sdk-design.md`

**Roadmap:** this is plan 1 of the milestone series in spec §6.6. M1–M8 each get their own plan when
started, written against the code that exists then.

## Global Constraints

- Target framework `net10.0` only; `global.json` pins SDK `10.0.302`, `rollForward: latestFeature`.
- Package prefix `Fluxer.Sdk`; root namespace of `Fluxer.Sdk.Core` is `Fluxer.Sdk`.
- `Nullable` enabled, `TreatWarningsAsErrors`, `AnalysisLevel` `latest-recommended`,
  `EnforceCodeStyleInBuild` true.
- Every `src/` project: `IsAotCompatible` true, `IsPackable` true, PublicAPI analyzers, XML docs
  generated, `EnablePackageValidation` true, SourceLink, `.snupkg` symbols, deterministic,
  `ContinuousIntegrationBuild` when `CI=true`.
- Every package version is the single `<Version>` in root `Directory.Build.props` (starts `0.0.0`).
- License MIT; copyright `Fluxer.Sdk contributors`. Repository owner unknown: use MSBuild property
  `FluxerRepositoryOwner` = `OWNER` as the only placeholder; all URLs derive from it.
- Style: file-scoped namespaces, `sealed` by default, `Async` suffix + `CancellationToken` last,
  `ConfigureAwait(false)` in `src/`, comments only where intent isn't obvious, concise XML docs on
  every public member.
- Conventional Commits; every commit ends with
  `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Package versions: latest stable at implementation time, declared only in
  `Directory.Packages.props`. Verify current API/usage with Context7 or Microsoft Learn before
  writing config for xUnit v3/MTP, code coverage, DocFX and release-please.
- Agent rules (from the user's global CLAUDE.md): no blanket process kills; edit files only with
  Read/Edit/Write; search with Grep/Glob; one purpose per Bash call; don't `cd`; prefer
  `git`/`dotnet`/`npm`/`./scripts/*.sh` commands.
- Work on branch `m0-foundation`; merge to `main` after the final review.

## Review Focus

1. **JSON snowflake edge inputs** — numbers above 2^53, negative numbers, empty/whitespace strings,
   non-numeric strings must fail with `JsonException`, not wrap or silently become 0 (Task 3).
2. **Culture** — `Snowflake.ToString()`/`Parse` must be culture-invariant (e.g. under `tr-TR`)
   (Task 2).
3. **Pre-epoch timestamps** — `Snowflake.FromTimestamp` with a date before 2015-01-01 throws
   `ArgumentOutOfRangeException` (Task 2).
4. **Line endings across OSes** — Windows CRLF checkouts must not make `dotnet format
   --verify-no-changes` fail on Linux CI or vice versa (Task 1, verified in Task 4).
5. **Public API drift** — adding a public member without updating `PublicAPI.Unshipped.txt` must
   fail the build (Task 2).

---

### Task 1: Repository hygiene and SDK pin

**Files:**
- Create: `.gitignore`, `.gitattributes`, `.editorconfig`, `global.json`, `nuget.config`,
  `LICENSE`, `NOTICE`

**Interfaces:**
- Produces: SDK pin and style rules every later task builds under.

- [ ] **Step 1: Create branch** — `git switch -c m0-foundation`.
- [ ] **Step 2: Write `.gitignore`** — standard `dotnet new gitignore` output plus `artifacts/`,
  `TestResults/`, `coverage/`, `docs/_site/`, `docs/api/`, `*.user-secrets.json`.
- [ ] **Step 3: Write `.gitattributes`** — `* text=auto eol=lf`; `*.sln`, `*.cmd`, `*.bat`,
  `*.ps1` `eol=crlf`; binary patterns for images/`.snk`.
- [ ] **Step 4: Write `.editorconfig`** — `root = true`; 4-space C#, 2-space for json/yml/xml/props/
  csproj; `end_of_line = lf`; `insert_final_newline = true`; C# rules as **warnings** (so
  `EnforceCodeStyleInBuild` turns them into errors): file-scoped namespaces, `var` when type is
  apparent, expression-bodied members when single line, `using` placement outside namespace with
  System first, naming (`_camelCase` private fields, `PascalCase` constants, `I` interface prefix,
  `Async` suffix on async methods), `CA2007` (ConfigureAwait) = warning in `src/**`, = none in
  `tests/**` and `samples/**`; `CA1707` none in `tests/**` (underscored test names).
- [ ] **Step 5: Write `global.json`** — `{"sdk":{"version":"10.0.302","rollForward":"latestFeature"},
  "test":{"runner":"Microsoft.Testing.Platform"}}`.
- [ ] **Step 6: Write `nuget.config`** — clear sources; only `nuget.org`; package source mapping
  `*` → nuget.org.
- [ ] **Step 7: Write `LICENSE`** (MIT, `Copyright (c) 2026 Fluxer.Sdk contributors`) and `NOTICE`
  (generated XML docs and `specs/` derive from the Fluxer OpenAPI document, © Fluxer contributors,
  AGPL-3.0, https://github.com/fluxerapp/fluxer; `specs/` is not shipped in packages).
- [ ] **Step 8: Verify** — `dotnet --version` prints `10.0.3xx`.
- [ ] **Step 9: Renormalize and commit** — `git add --renormalize .` then add the new files;
  commit `chore: add repository hygiene and SDK pin`.

### Task 2: Build infrastructure, Core project, `Snowflake`

**Files:**
- Create: `Directory.Build.props`, `Directory.Packages.props`, `src/Directory.Build.props`,
  `tests/Directory.Build.props`, `Fluxer.Sdk.slnx`
- Create: `src/Fluxer.Sdk.Core/Fluxer.Sdk.Core.csproj`, `src/Fluxer.Sdk.Core/Snowflake.cs`,
  `src/Fluxer.Sdk.Core/PublicAPI.Shipped.txt`, `src/Fluxer.Sdk.Core/PublicAPI.Unshipped.txt`,
  `src/Fluxer.Sdk.Core/README.md` (package readme)
- Create: `tests/Fluxer.Sdk.Core.Tests/Fluxer.Sdk.Core.Tests.csproj`,
  `tests/Fluxer.Sdk.Core.Tests/SnowflakeTests.cs`

**Interfaces:**
- Produces (namespace `Fluxer.Sdk`, assembly `Fluxer.Sdk.Core`):
  ```csharp
  public readonly record struct Snowflake(ulong Value)
      : IComparable<Snowflake>, ISpanFormattable, IUtf8SpanFormattable, ISpanParsable<Snowflake>
  {
      public const long EpochMilliseconds = 1_420_070_400_000; // 2015-01-01T00:00:00Z
      public static DateTimeOffset Epoch { get; }
      public DateTimeOffset CreatedAt { get; }
      public static Snowflake FromTimestamp(DateTimeOffset timestamp); // lowest id at that ms
      public static Snowflake Parse(string s);  // + ISpanParsable members, TryParse overloads
      public static implicit operator ulong(Snowflake id);
      public static implicit operator Snowflake(ulong value);
      // <, <=, >, >= operators; ToString() => invariant decimal digits
  }
  ```
- Root `Directory.Build.props` exposes `FluxerRepositoryOwner`, `Version`, shared metadata
  (`Authors`, `PackageLicenseExpression` MIT, `PackageProjectUrl`, `RepositoryUrl`,
  `PackageTags` `fluxer;bot;sdk;chat`).
- `src/Directory.Build.props`: packaging, AOT, PublicAPI analyzers (`AdditionalFiles` for both
  PublicAPI files), `GenerateDocumentationFile`, `EnablePackageValidation`, symbols,
  `PackageReadmeFile` → project `README.md`, `InternalsVisibleTo` `$(AssemblyName).Tests`.
- `tests/Directory.Build.props`: `IsPackable` false, `OutputType Exe`, xUnit v3 + MTP runner,
  Shouldly, code coverage extension, global usings `Xunit` and `Shouldly`.

Epoch note: verified by decoding two real Fluxer ids (guild `1529905932924878848` → 2026-07-23,
`1570831716761731072` → 2026-11-13); Discord's 2015 epoch is the only plausible fit.

- [ ] **Step 1: Write build props, package props, slnx, csproj files and empty PublicAPI files**
  (`PublicAPI.Shipped.txt` contains `#nullable enable`; Unshipped empty but for the same header).
- [ ] **Step 2: Write the failing tests** in `SnowflakeTests.cs`:
  ```csharp
  [Fact] public void CreatedAt_decodes_timestamp_bits() =>
      new Snowflake(1529905932924878848).CreatedAt
          .ShouldBe(DateTimeOffset.FromUnixTimeMilliseconds(1_420_070_400_000 + (1529905932924878848 >> 22)));
  [Fact] public void FromTimestamp_round_trips_to_millisecond() { var t = DateTimeOffset.Parse("2026-11-13T16:04:25.918Z"); Snowflake.FromTimestamp(t).CreatedAt.ShouldBe(t); }
  [Fact] public void FromTimestamp_before_epoch_throws() =>
      Should.Throw<ArgumentOutOfRangeException>(() => Snowflake.FromTimestamp(new DateTimeOffset(2014, 12, 31, 0, 0, 0, TimeSpan.Zero)));
  [Fact] public void ToString_is_invariant_digits() { /* set CultureInfo.CurrentCulture = tr-TR in try/finally */ new Snowflake(1234567890123).ToString().ShouldBe("1234567890123"); }
  [Theory, InlineData("0", 0UL), InlineData("18446744073709551615", ulong.MaxValue)] public void Parse_accepts_valid(string s, ulong v) => Snowflake.Parse(s).Value.ShouldBe(v);
  [Theory, InlineData(""), InlineData(" 1"), InlineData("-1"), InlineData("1.0"), InlineData("18446744073709551616"), InlineData("abc")] public void TryParse_rejects_invalid(string s) => Snowflake.TryParse(s, null, out _).ShouldBeFalse();
  [Fact] public void Comparison_orders_by_value() => (new Snowflake(1) < new Snowflake(2)).ShouldBeTrue();
  [Fact] public void TryFormat_utf8_writes_digits() { Span<byte> b = stackalloc byte[32]; new Snowflake(42).TryFormat(b, out var n, default, null).ShouldBeTrue(); Encoding.UTF8.GetString(b[..n]).ShouldBe("42"); }
  ```
- [ ] **Step 3: Run and verify failure** — `dotnet test` → compile error, `Snowflake` not found.
- [ ] **Step 4: Implement `Snowflake`** in `src/Fluxer.Sdk.Core/Snowflake.cs`. Parsing uses
  `NumberStyles.None` + `CultureInfo.InvariantCulture` (rejects whitespace, signs, decimals).
  Add every public member to `PublicAPI.Unshipped.txt` (use the analyzer's code fix output).
- [ ] **Step 5: Verify pass** — `dotnet build -c Release` (0 warnings) and `dotnet test` all green.
- [ ] **Step 6: Verify the API gate** — temporarily add `public static int Probe => 0;`, confirm
  `dotnet build` fails with `RS0016`, remove it.
- [ ] **Step 7: Commit** — `feat(core): add build infrastructure and Snowflake`.

### Task 3: JSON support for `Snowflake`

**Files:**
- Create: `src/Fluxer.Sdk.Core/Serialization/SnowflakeJsonConverter.cs`
- Modify: `src/Fluxer.Sdk.Core/Snowflake.cs` (add `[JsonConverter(typeof(SnowflakeJsonConverter))]`)
- Test: `tests/Fluxer.Sdk.Core.Tests/Serialization/SnowflakeJsonConverterTests.cs`

**Interfaces:**
- Produces: `public sealed class SnowflakeJsonConverter : JsonConverter<Snowflake>` in
  `Fluxer.Sdk.Serialization`. Reads JSON string or number; writes string. Also
  supports property-name (dictionary key) read/write. AOT-safe (no reflection).

- [ ] **Step 1: Write failing tests** — use a test-local `[JsonSerializable(typeof(Snowflake))]`
  `[JsonSerializable(typeof(Dictionary<Snowflake, int>))]` source-gen context:
  - `"\"1529905932924878848\""` and `1529905932924878848` both deserialize to that value.
  - Serializing `new Snowflake(42)` yields `"\"42\""`.
  - `Dictionary<Snowflake,int>{[42]=1}` round-trips as `{"42":1}`.
  - `-1`, `1.5`, `"\"\""`, `"\" 1\""`, `"\"abc\""`, `"true"`, `"null"`, `18446744073709551616`
    each throw `JsonException`.
- [ ] **Step 2: Run and verify failure** — `dotnet test` → compile error.
- [ ] **Step 3: Implement the converter**; number path uses `reader.TryGetUInt64`, string path
  uses `Snowflake.TryParse` on `reader.ValueSpan` (UTF-8, via `ISpanParsable` on chars or
  `Utf8Parser`). Update `PublicAPI.Unshipped.txt`.
- [ ] **Step 4: Verify pass** — `dotnet test`.
- [ ] **Step 5: Commit** — `feat(core): add Snowflake JSON converter`.

### Task 4: CI workflows and local quality gates

**Files:**
- Create: `.config/dotnet-tools.json` (local tools: `dotnet-reportgenerator-globaltool`, `docfx`)
- Create: `.github/workflows/ci.yml`, `.github/workflows/codeql.yml`,
  `.github/workflows/scorecard.yml`, `.github/dependabot.yml`
- Create: `scripts/coverage.sh`

**Interfaces:**
- Produces: the exact commands CI runs, runnable locally:
  `dotnet format --verify-no-changes`, `dotnet build -c Release`, `dotnet test -c Release
  --no-build --coverage --coverage-output-format cobertura`, `./scripts/coverage.sh` (merges
  cobertura reports with ReportGenerator, fails below 85% line coverage of `src/` excluding
  `*.g.cs`), `dotnet pack -c Release --no-build -o artifacts/packages`.

- [ ] **Step 1: Add the tool manifest** — `dotnet new tool-manifest`, `dotnet tool install` both
  tools (latest stable).
- [ ] **Step 2: Write `scripts/coverage.sh`** — bash, `set -euo pipefail`, runs ReportGenerator
  with `-reports:**/TestResults/**/*.cobertura.xml`, `-targetdir:coverage`,
  `-reporttypes:Cobertura;MarkdownSummaryGithub;Html`, `-filefilters:-*.g.cs`, threshold
  `lineCoverage=85` (verify the flag name for the installed ReportGenerator version).
- [ ] **Step 3: Write `ci.yml`** — triggers: push to `main`, pull_request, workflow_dispatch;
  `permissions: contents: read`; concurrency group per ref with cancel-in-progress; job `build`
  on `ubuntu-latest` and `windows-latest` matrix: checkout (`fetch-depth: 0`), `actions/setup-dotnet`
  using `global-json-file`, NuGet cache, `dotnet tool restore`, format check (ubuntu only), build,
  test with coverage, coverage gate (ubuntu only, summary to `$GITHUB_STEP_SUMMARY`), pack
  (ubuntu only), upload packages artifact. Env `CI=true`, `DOTNET_NOLOGO=true`. Pin actions to
  major versions.
- [ ] **Step 4: Write `codeql.yml`** (csharp, `build-mode: manual` running `dotnet build`,
  weekly schedule + PR), `scorecard.yml` (`ossf/scorecard-action`, weekly + push to `main`,
  SARIF upload) and `dependabot.yml` (nuget + github-actions, weekly, grouped minor/patch).
- [ ] **Step 5: Verify locally** — run each command from the Interfaces block in order; all
  succeed; coverage report shows ≥ 85%; `artifacts/packages` contains
  `Fluxer.Sdk.Core.0.0.0.nupkg` and `.snupkg`.
- [ ] **Step 6: Verify line-ending robustness** — `git ls-files --eol` shows `i/lf w/lf` (or
  `w/crlf` only for crlf-attributed files) for all text files.
- [ ] **Step 7: Commit** — `ci: add build, test, coverage and CodeQL workflows`.

### Task 5: Release pipeline

**Files:**
- Create: `release-please-config.json`, `.release-please-manifest.json`,
  `.github/workflows/release.yml`, `CHANGELOG.md`
- Modify: `Directory.Build.props` (annotate `<Version>` line with `<!-- x-release-please-version -->`)

**Interfaces:**
- Produces: release-please `release-type: simple`, single component at repo root, version
  `0.0.0`, `bump-minor-pre-major: true`, `bump-patch-for-minor-pre-major: true`, extra-files →
  `Directory.Build.props` (generic updater), changelog sections for feat/fix/perf/docs/deps.

- [ ] **Step 1: Write release-please config + manifest** (`{".": "0.0.0"}`).
- [ ] **Step 2: Write `release.yml`** — on push to `main`: job `release-please`
  (`googleapis/release-please-action`, outputs `release_created`, `tag_name`); job `publish`
  when `release_created`: checkout tag, setup-dotnet, build, test, pack with
  `-p:ContinuousIntegrationBuild=true`, `NuGet/login` (Trusted Publishing, `permissions:
  id-token: write`, user from secret `NUGET_USER`), `dotnet nuget push artifacts/packages/*.nupkg
  --api-key ${{ steps.login.outputs.NUGET_API_KEY }} --source https://api.nuget.org/v3/index.json
  --skip-duplicate`, upload `.nupkg`/`.snupkg` to the GitHub Release. Verify current
  `NuGet/login` action inputs/outputs before writing.
- [ ] **Step 3: Write `CHANGELOG.md`** — heading only; release-please owns the rest.
- [ ] **Step 4: Verify** — `dotnet pack -c Release -o artifacts/packages` still produces
  `0.0.0`; temporarily set `<Version>0.1.0</Version>`, confirm the package version follows, revert.
- [ ] **Step 5: Commit** — `ci: add release-please and NuGet publish pipeline`.

### Task 6: Documentation site skeleton

**Files:**
- Create: `docs/docfx.json`, `docs/index.md`, `docs/toc.yml`, `docs/articles/toc.yml`,
  `docs/articles/getting-started.md`, `docs/articles/introduction.md`
- Create: `.github/workflows/docs.yml`

**Interfaces:**
- Produces: `dotnet docfx docs/docfx.json` builds `docs/_site` with API reference generated from
  `src/**/*.csproj` (output `docs/api/`), articles section, `warningsAsErrors: true`.

- [ ] **Step 1: Write `docfx.json`, toc files and articles** — `introduction.md`: what Fluxer.Sdk
  is, package table from spec §5.1 (later packages marked "planned"); `getting-started.md`:
  install placeholder + "coming in 0.1.0" note; `index.md`: landing page linking both and the
  API reference.
- [ ] **Step 2: Verify** — `dotnet docfx docs/docfx.json` succeeds with 0 warnings and
  `docs/_site/api/Fluxer.Sdk.Snowflake.html` exists.
- [ ] **Step 3: Write `docs.yml`** — on release published + workflow_dispatch: build docs, upload
  pages artifact, deploy with `actions/deploy-pages` (`permissions: pages: write, id-token: write`).
  Add a docs build step to `ci.yml` (ubuntu only) so broken docs fail PRs.
- [ ] **Step 4: Commit** — `docs: add DocFX site skeleton and deployment workflow`.

### Task 7: Contributor and community files

**Files:**
- Create: `README.md`, `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md`, `SECURITY.md`, `AGENTS.md`,
  `CLAUDE.md`, `.github/PULL_REQUEST_TEMPLATE.md`, `.github/ISSUE_TEMPLATE/bug_report.yml`,
  `.github/ISSUE_TEMPLATE/feature_request.yml`, `.github/ISSUE_TEMPLATE/config.yml`,
  `.github/CODEOWNERS`

**Interfaces:**
- Produces: `AGENTS.md` is the single source of truth for contributors and coding agents; other
  files link to it rather than repeat it.

- [ ] **Step 1: Write `README.md`** — one-paragraph pitch, status badge row (CI, NuGet, docs — URLs
  use `OWNER`), status "pre-release, under active development", package table, planned quick-start
  snippet from spec §5.5 marked "planned API", links to docs/CONTRIBUTING/LICENSE.
- [ ] **Step 2: Write `AGENTS.md`** — repo layout (spec §6.1), build/test/format/coverage/pack/docs
  commands from Task 4, coding standards (Global Constraints), testing conventions (test names
  `Method_condition_expected` style with underscores, one behaviour per test, fakes over mocks),
  PublicAPI file workflow, Conventional Commit types and scopes (`core`, `rest`, `gateway`, `client`,
  `hosting`, `generator`, `api`, `ci`, `docs`), generated-code rule (never hand-edit `*.g.cs`), and
  the user's global agent rules. `CLAUDE.md` contains one line: `See [AGENTS.md](AGENTS.md).`
- [ ] **Step 3: Write `CONTRIBUTING.md`** (workflow: issue → branch → PR, Conventional Commits,
  link to AGENTS.md for commands), `CODE_OF_CONDUCT.md` (Contributor Covenant 2.1, contact via
  GitHub private vulnerability reporting/maintainer), `SECURITY.md` (supported versions: latest
  minor; report via GitHub private vulnerability reporting; never post tokens).
- [ ] **Step 4: Write templates and CODEOWNERS** — PR template checklist (tests, PublicAPI files,
  docs, Conventional title); issue forms with SDK version, .NET version, Fluxer instance/version
  fields; CODEOWNERS `* @OWNER`.
- [ ] **Step 5: Verify** — `dotnet docfx docs/docfx.json` still clean; all relative links in the
  new markdown files resolve (Grep for `](` and check targets exist).
- [ ] **Step 6: Commit** — `docs: add contributor, community and agent guidance`.

### Task 8: Architecture decision records

**Files:**
- Create: `docs/adr/README.md` (index + template), `docs/adr/0001-record-architecture-decisions.md`,
  `docs/adr/0002-hybrid-generated-rest-layer.md`, `docs/adr/0003-package-layout-and-naming.md`,
  `docs/adr/0004-net10-aot-first.md`, `docs/adr/0005-upstream-change-and-version-skew-policy.md`

**Interfaces:**
- Produces: ADR format — Status, Context, Decision, Consequences; ≤ 1 page each; content taken from
  spec §4, §5.1, §5.2, §5.2.1, §5.7, §6.4 and §8.

- [ ] **Step 1: Write the ADRs** (status `Accepted`, date 2026-12-11).
- [ ] **Step 2: Link** `docs/adr/README.md` from `AGENTS.md` and `CONTRIBUTING.md`.
- [ ] **Step 3: Verify** — links resolve; `dotnet format --verify-no-changes`, `dotnet build -c
  Release`, `dotnet test` still green.
- [ ] **Step 4: Commit** — `docs: add initial architecture decision records`.

### Task 9: Milestone close-out

- [ ] **Step 1: Full verification** — run every command in Task 4's Interfaces block plus
  `dotnet docfx docs/docfx.json` from a clean clone of the branch (`git clone . <scratch dir>`)
  to prove nothing depends on untracked files.
- [ ] **Step 2: Whole-branch review** (reviewer subagent) against this plan and the spec.
- [ ] **Step 3: Merge** — `git switch main`, `git merge --no-ff m0-foundation`.
