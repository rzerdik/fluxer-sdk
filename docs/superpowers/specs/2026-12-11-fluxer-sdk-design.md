# Fluxer .NET SDK — Design

Status: draft · Date: 2026-12-11

## 1. Intent

A .NET 10 SDK that lets .NET developers build Fluxer bots, in the spirit of Discord.Net. It is a
product in its own right: the goal is to be **substantially better than the existing Fluxer .NET
libraries** in API coverage, docs, UX, maintainability and reliability. Existing Fluxer .NET
projects are deliberately **not** studied or used as inspiration; Discord.Net may be.

Fluxer (https://fluxer.com, AGPL-3.0, self-hostable) is a Discord-like chat platform with a REST
API (OpenAPI 3.1 published per instance), a WebSocket gateway, and LiveKit-based voice.

## 2. Goals, non-goals, anti-goals

### Goals
- Full coverage of everything a **bot token** can do: every bot-accessible REST operation, the full
  gateway protocol, webhooks, instance discovery.
- Discord.Net-familiar mental model, with modern .NET ergonomics.
- Works against any Fluxer instance (official or self-hosted) and tolerates version skew.
- Stays current with Fluxer automatically: a scheduled job detects upstream changes and opens a PR
  with regenerated code and a readable change report, for a human or agent to approve.
- Production-grade engineering: CI/CD, SemVer releases to NuGet, docs site, tests, coding standards.

### Measurable quality bar ("substantially better")
| Area | Bar |
|---|---|
| Coverage | 100% of bot-accessible operations in the official spec; a generated coverage table is published in the docs. |
| Freshness | Upstream API change reflected in an open PR within 24 h. |
| Docs | Every public member has XML docs; docs site with getting-started, task guides, a Discord.Net migration guide, API reference. Every code snippet in docs comes from a compiled sample (no rotting snippets). |
| First bot | A working ping bot in ≤ 15 lines; a hosted bot in ≤ 25. |
| Reliability | Automatic reconnect/resume, sharding, rate limits honoured proactively (no 429s in normal operation), handlers can never stall the gateway. |
| Modern .NET | Native AOT and trimming compatible (zero warnings, verified in CI); first-class DI/Generic Host; OpenTelemetry traces and metrics; structured logging. |
| Stability | Public API tracked (PublicAPI analyzers + package validation); breaking changes only in majors after 1.0. |
| Quality | Warnings as errors; hand-written code ≥ 85% line coverage; gateway behaviour tested against a simulated server; nightly integration tests against a real instance. |

### Non-goals
- User-account (self-bot) routes, auth/registration flows, billing/premium/Operator Pass, the Admin
  API. They are excluded by the generator, not hand-filtered.
- Slash commands / interactions — Fluxer has none.
- Target frameworks other than `net10.0` for now.

### Anti-goals (a failure even if it "works")
- A thin generated wrapper that feels machine-made (`MessageResponseSchema`, wrapper types for every
  `anyOf`).
- Public API churning on every Fluxer release without review.
- Event handlers able to block heartbeats or the read loop.
- Silent data loss on unknown fields or enum values from newer servers.
- Docs that drift from the code.

## 3. Constraints and facts

- REST: OpenAPI 3.1 at `{api}/v1/openapi.json`; official spec has 465 operations, 781 schemas;
  ~150 operations accept `botToken`, ~87 need no auth (webhook execution, instance, gateway info).
  Operation IDs are present on all operations. Snowflakes are typed `anyOf [string, integer]`
  with `format: snowflake`. ~750 `anyOf` occurrences, mostly nullable patterns.
- Discovery: `GET {origin}/.well-known/fluxer` returns `endpoints.api_public`, `endpoints.gateway`,
  `version`, `features`, `limits`. Official: API `https://fluxer.com/api`, gateway
  `wss://gateway.fluxer.com`. Self-hosted example (reference instance): `https://fluxer.janha.cz`
  → API `/api`, gateway `/gateway`.
- Instances differ: reference instance is `2026.1208.*`, official `2026.1211.*`; reference lacks 6
  operations and differs in 84 schemas. Features (premium, voice, discovery) vary per instance.
- Auth: `Authorization: Bot <token>`; gateway Identify takes the raw token.
- Rate limits: per-route buckets plus a global 50 req/s; headers `X-RateLimit-Limit/Remaining/
  Reset/Reset-After/Bucket/Scope/Global`, `Retry-After`; 429 body has `retry_after` (decimal s)
  and `global`.
- Gateway: `?v=1&encoding=json&compress=zstd-stream&stream=1`; JSON only; one zstd
  decompressor and one compressor per connection; opcodes 0–16 and 28; **no intents** — filtering
  via `ignored_events` (≤ 256) and Identify session `flags`; Resume window 60 s, replay buffer 4,096
  events; op 9 always `d:false`; op 7 → new socket + Resume; close codes 4000–4012; session starts
  6 per shard per 60 s; 600 payloads per 60 s per socket; presence 5 per 20 s; shard formula
  `(guild_id >> 22) % shard_count`, ≤ 2,500 guilds per shard. Bots receive guilds as
  `unavailable` in READY then a `GUILD_CREATE` burst; members are partial.
- ~100 dispatch event types; several Fluxer-specific (e.g. `PASSIVE_UPDATES`, `GUILD_SYNC`,
  `MESSAGE_REACTION_ADD_MANY`, `CALL_*`, `VOICE_SIGNAL`).
- Gateway events are **not** in the OpenAPI spec; their source of truth is the docs
  (`fluxer_docs/src/content/docs/gateway/*.md` in `fluxerapp/fluxer`) and gateway source. Upstream
  tags are per component: `fluxer-api@…`, `fluxer-gateway@…`, `fluxer-docs@…`.
- Voice: LiveKit; gateway op 4 → `VOICE_SERVER_UPDATE` with endpoint + token. Sending audio needs a
  LiveKit client; no first-party LiveKit media SDK for .NET is known — feasibility is a risk.
- Zstandard is in-box only from .NET 11 (`System.IO.Compression`); on `net10.0` a managed package
  (ZstdSharp.Port) is required.
- NuGet: `Fluxer.Net` is taken by another project. This SDK uses the **`Fluxer.Sdk`** prefix.

## 4. Approaches considered

| | Approach | Trade-off |
|---|---|---|
| A | Generate the whole SDK with Kiota/NSwag | Full coverage, auto-sync; clumsy machine-made API, every upstream change is a breaking change, would need hand wrapping anyway. |
| B | Hand-write everything; spec only for drift detection | Best API; slowest to full coverage; sync PRs carry only a report. |
| **C** | **Hybrid (chosen)** | Our own generator turns the committed spec into a clean, idiomatic low-level REST layer; the high-level Discord.Net-style layer (client, entities, cache, events, gateway) is hand-written. Sync PRs carry real code plus a report; compile/test failures pinpoint hand-written follow-ups. Upfront cost: the generator. |

Chosen by the user: **C**.

## 5. Architecture

### 5.1 Packages (all `net10.0`, one shared version)

| Package | Contents |
|---|---|
| `Fluxer.Sdk.Core` | `Snowflake`, `Optional<T>`, permissions, shared enums/flags, CDN/URL helpers, exceptions, instance discovery models, JSON infrastructure. |
| `Fluxer.Sdk.Rest` | HTTP pipeline, rate limiter, generated models + resource clients (`FluxerRestClient`), hand-written ergonomic overloads, webhook client (`FluxerWebhookClient`), discovery client. Usable standalone. |
| `Fluxer.Sdk.Gateway` | Gateway connection, zstd transport, heartbeat/resume/reconnect, shard manager, command rate limiting, typed gateway payloads/events. Usable standalone. |
| `Fluxer.Sdk` | High-level `FluxerClient`: entities, cache, event pipeline, interactivity helpers. The package most users install. |
| `Fluxer.Sdk.Hosting` | Generic Host / DI integration, options binding, DI event handlers, health checks. |
| `Fluxer.Sdk.Commands` | Text-command framework (later milestone). |
| `Fluxer.Sdk.Voice` | Voice audio (later milestone, pending feasibility). |

### 5.2 The generator (`tools/Fluxer.Sdk.Generator`)
- Console tool built on `Microsoft.OpenApi` (v2+, OpenAPI 3.1). Input: `specs/openapi.json`
  (normalized official spec) + `specs/generator.json` (config). Output: committed `*.g.cs` files
  under `src/Fluxer.Sdk.Rest/Generated/` so every change is reviewable in a diff.
- Selection: operations whose security includes `botToken`, plus unauthenticated webhook,
  instance and gateway operations. Config can include/exclude by operationId or tag.
- Naming: PascalCase C# names; strips `Schema`/`Response` noise per config rules; rename map in
  config for anything that still reads badly. Resource clients grouped by tag/path
  (`rest.Channels`, `rest.Guilds`, `rest.Messages`, `rest.Webhooks`, …), methods from operationId
  (`CreateMessageAsync`).
- Type mapping: `format: snowflake` → `Snowflake`; `anyOf [T, null]` → `T?`; string enums →
  extensible `readonly record struct` (known static values + raw string, never throws); integer
  enums → C# enums (unknown values preserved); bitfields → `[Flags]` enums; optional+nullable PATCH
  fields → `Optional<T?>`; multipart endpoints → file-upload overloads. Unmappable shapes fall back
  to `JsonElement` and are listed in a generator report — never silent.
- Models are `sealed record`s with `init` properties and an `ExtensionData` bag so unknown fields
  survive round-trips. STJ source-generated `JsonSerializerContext` for AOT.
- Also generates from `specs/gateway-events.json` (hand-maintained catalog: event name → payload
  type, reusing REST models where the docs say so) the gateway dispatch table and payload types.
- Snapshot-tested (Verify) against a small fixture spec.
- Upstream breaking changes: the generator stays stateless; `PublicAPI.Shipped.txt` is the memory
  of what shipped. When a sync PR removes or renames shipped API, the reviewer (human or agent)
  either adds a `deprecations` entry in `generator.json` (generator emits an `[Obsolete]` alias
  until the next major) or accepts the break. Pre-1.0 breaks are allowed and called out in the
  CHANGELOG; post-1.0 unshimmable breaks require a major bump. Sync PRs use `feat(api):` /
  `feat(api)!:` commit titles so release-please versions them correctly.

### 5.2.1 Version skew rules
- No minimum server version is enforced; the SDK targets the newest official spec.
- Deserialization never fails on missing or extra fields: no `[JsonRequired]`/`required` on
  response models. Spec-required fields map to non-nullable C# types (good ergonomics); a value an
  older server omits stays at its default. Unknown enum values and fields are preserved.
- An operation an instance doesn't have fails with `FluxerNotFoundException` whose message hints
  at version skew (instance `version` from discovery included). No per-operation version metadata.

### 5.3 REST
- `HttpClient`-based, `IHttpClientFactory`-friendly; one `FluxerRestClient` per token.
- Rate limiter: proactive per-bucket tracking from headers (route → bucket hash mapping learned at
  runtime), global 50/s limiter, global pause on `global: true` 429s, `retry_after` from body.
  Queues requests per bucket instead of failing. Bounded retries for 5xx/transient network errors
  with jittered backoff. All behaviour configurable.
- Errors: `FluxerHttpException` (status, Fluxer error `code`, message, field errors), with typed
  subclasses for common cases (`FluxerRateLimitedException`, `FluxerNotFoundException`,
  `FluxerForbiddenException`). Fluxer error codes surface as an extensible `FluxerErrorCode`.
- Instance resolution: `FluxerClientOptions.Instance` (default `https://fluxer.com`); discovery
  resolves API and gateway URLs; explicit URL overrides allowed. Discovered `features`/`limits`
  exposed on the client.

### 5.4 Gateway
- `GatewayConnection` per shard: `ClientWebSocket`, zstd-stream transport (pluggable; optional
  uncompressed), pooled buffers, one read loop that only parses and enqueues.
- Lifecycle: Hello → Identify/Resume → Ready/Resumed; heartbeat with jitter, ACK tracking and
  zombie detection; op 1 requests; op 7 reconnect+resume; op 9 → re-identify; close-code policy
  table (resumable / re-identify / fatal with clear exception, e.g. 4004 bad token, 4010/4011 shard,
  4012 version); exponential backoff with jitter.
- `ShardManager`: auto shard count from `GET /gateway/bot` or explicit; start pacing respecting
  6 starts/shard/60 s; per-shard status; guild → shard routing.
- Outbound command limiter: 600/60 s per socket, presence 5/20 s, guild-members request limits;
  queue between Identify and Ready capped below 64.
- `ignored_events` computed automatically: the union of events the cache needs and events that have
  subscribers is received; everything else is ignored (overridable). Session flags configurable.
- Gateway events are strongly typed records; unknown events surface as `UnknownGatewayEvent`
  (raw JSON) rather than being dropped.

### 5.5 High-level client (`Fluxer.Sdk`)
- `FluxerClient` (single or auto-sharded under one type; Discord.Net's split between
  `DiscordSocketClient` and `DiscordShardedClient` is collapsed).
- Entities: one model per concept (`Guild`, `Channel` hierarchy, `Message`, `User`, `Member`,
  `Role`, `Emoji`, …) with behaviour methods (`message.ReplyAsync`, `channel.SendMessageAsync`,
  `member.AddRoleAsync`). Avoids Discord.Net's `IGuild`/`SocketGuild`/`RestGuild` triplication.
- Cache: configurable policy (guilds/channels/roles always; members, users, messages, presences
  opt-in with size limits). Thread-safe, updated from gateway events in order before handlers run.
  `GetX` (cache only) vs `FetchXAsync` (REST) naming is explicit.
- Event pipeline: the gateway read loop never runs user code. Events go through a dispatcher with
  configurable concurrency (default: parallel across channels, ordered within a channel). Every
  handler gets a `CancellationToken`; exceptions are logged and raised as `HandlerFailed`, never
  swallowed silently or allowed to kill the connection. Slow-handler warnings.
- Subscription styles: C# events (`client.MessageCreated += …`), DI handlers
  (`IEventHandler<MessageCreated>`), and `await client.WaitForAsync<MessageCreated>(predicate,
  timeout)` for interactive flows.

```csharp
await using var client = new FluxerClient(new() { Token = Environment.GetEnvironmentVariable("FLUXER_TOKEN")! });

client.MessageCreated += async (e, ct) =>
{
    if (e.Message.Content == "!ping")
        await e.Message.ReplyAsync("pong", ct);
};

await client.StartAsync();
await Task.Delay(Timeout.Infinite);
```

### 5.6 Hosting
```csharp
builder.Services.AddFluxer(builder.Configuration.GetSection("Fluxer"))
    .AddEventHandler<PingHandler>();

sealed class PingHandler : IEventHandler<MessageCreated>
{
    public async ValueTask HandleAsync(MessageCreated e, CancellationToken ct)
    {
        if (e.Message.Content == "!ping") await e.Message.ReplyAsync("pong", ct);
    }
}
```
- Hosted service manages start/stop and graceful shutdown; scoped DI per event; health check
  reporting gateway/shard state; options validated on start.

### 5.7 Observability and AOT
- `ILogger` via `LoggerMessage` source generators; event IDs documented.
- `ActivitySource("Fluxer.Sdk")`: REST requests, gateway sessions, event handling.
- `Meter("Fluxer.Sdk")`: request durations, rate-limit waits, gateway latency, reconnects,
  events/s, handler duration, cache sizes.
- All packages `IsAotCompatible`/`IsTrimmable`; CI publishes an AOT sample bot and fails on any
  trim/AOT warning.

### 5.8 Later milestones
- **Commands**: attribute-based modules, typed parameter parsing (users, channels, roles,
  snowflakes, enums, `TimeSpan`, custom readers), preconditions (permissions, roles, cooldowns,
  guild-only), auto-generated help, DI. Fills the gap left by Fluxer having no slash commands.
- **Voice**: signalling (join/leave, voice server info) ships with the gateway. Audio
  (`Fluxer.Sdk.Voice`) starts with a feasibility spike on LiveKit from .NET.

## 6. Repository and engineering

### 6.1 Layout
```
src/            Fluxer.Sdk.Core, .Rest, .Gateway, Fluxer.Sdk, .Hosting (later .Commands, .Voice)
tests/          one test project per package, Fluxer.Sdk.Generator.Tests,
                Fluxer.Sdk.IntegrationTests, Fluxer.Sdk.Benchmarks
tools/          Fluxer.Sdk.Generator (generate, diff, report commands)
specs/          openapi.json, fluxer-version.json, generator.json, gateway-events.json,
                instances/<host>.openapi.json (reference instance snapshot)
samples/        PingBot, HostedBot, AotBot (later CommandsBot) — also the docs snippet source
docs/           DocFX site (articles, api), adr/, superpowers/specs|plans
.github/        workflows, ISSUE_TEMPLATE, PULL_REQUEST_TEMPLATE, dependabot.yml, CODEOWNERS
root            Fluxer.Sdk.slnx, global.json, Directory.Build.props, Directory.Packages.props,
                .editorconfig, nuget.config, README, LICENSE, CONTRIBUTING, CODE_OF_CONDUCT,
                SECURITY, CHANGELOG, AGENTS.md (+ CLAUDE.md pointing to it)
```

> Update 2026-12-11: the solution (`Fluxer.Sdk.slnx`) and all test projects now live under `src/`
> next to the libraries (for example `src/Fluxer.Sdk.Core.Tests`); the `tests/` directory no longer
> exists. Future tools, samples and benchmarks also go in `src/`. Repo-wide config stays at the root.

### 6.2 Build and coding standards
- `global.json` pins the .NET 10 SDK; central package management; `Nullable` enabled;
  `TreatWarningsAsErrors`; `AnalysisLevel latest-recommended`; deterministic + SourceLink +
  `.snupkg` symbols; package validation against the last released version; PublicAPI analyzers.
- Style: `.editorconfig` enforced by `dotnet format --verify-no-changes` in CI; file-scoped
  namespaces; `sealed` by default; `Async` suffix + `CancellationToken` last on every async API;
  `ConfigureAwait(false)` in libraries; no sync-over-async; comments only where intent isn't
  obvious; concise XML docs on all public members.
- Tests: xUnit v3 on Microsoft.Testing.Platform, Shouldly assertions, hand-written fakes (stub
  `HttpMessageHandler`, in-process fake gateway server), Verify for generator snapshots,
  BenchmarkDotNet for JSON/gateway hot paths.
- Git: Conventional Commits; feature branches → PR → `main` (locally until the GitHub remote
  exists); ADRs in `docs/adr` for significant decisions.

### 6.3 CI/CD (GitHub Actions)
- `ci.yml` (PR + push): format check, build, unit tests (ubuntu + windows), coverage gate, pack +
  package validation, AOT sample publish, docs build.
- `integration.yml` (nightly + manual): runs against the reference instance with secrets
  (`FLUXER_TEST_INSTANCE`, `FLUXER_TEST_TOKEN`, `FLUXER_TEST_GUILD_ID`, `FLUXER_TEST_CHANNEL_ID`);
  writes only inside a dedicated test guild/channel and cleans up after itself.
- `api-sync.yml` (daily + manual), see 6.4.
- `release.yml`: release-please maintains a release PR (version bump + CHANGELOG from Conventional
  Commits); merging it tags `vX.Y.Z`, which packs and publishes all packages to nuget.org via NuGet
  Trusted Publishing (OIDC, no long-lived key) and creates a GitHub Release.
- `docs.yml`: builds DocFX and deploys to GitHub Pages on release.
- `codeql.yml`, Dependabot (NuGet + Actions), OpenSSF Scorecard.
- Versioning: SemVer; `0.x` previews until the public API settles; all packages share one version.

### 6.4 API sync automation
Daily job:
1. Fetch official `/.well-known/fluxer` + `openapi.json`, and the same from the reference instance.
2. Normalize (stable key order) and compare with `specs/`.
3. Check latest `fluxer-gateway@` / `fluxer-docs@` tags in `fluxerapp/fluxer`; if newer than
   recorded, diff `fluxer_docs/src/content/docs/gateway/*.md` between the recorded and latest tags.
4. On any change: update `specs/`, run the generator, build, test, and run the PublicAPI diff.
5. Write a report: added/removed/changed bot-relevant operations and schemas, breaking-change
   flags, gateway doc diff, official vs reference instance skew, build/test results, and a
   follow-up checklist written for a human or coding agent.
6. Open or update a single PR (`automation/api-sync`, label `api-sync`) with the regenerated code and
   the report as its body; draft if the build or tests fail. Uses a GitHub App token so CI runs on
   the PR.

### 6.5 Delivery workflow
The main session orchestrates; specialized subagents do implementation, testing, review and docs per
plan task, following the global rules in the user's CLAUDE.md. Each task: implement (TDD) → spec
review → code-quality review → merge.

### 6.6 Milestones
| M | Scope | Exit |
|---|---|---|
| 0 | Repo foundation: build infra, standards, AGENTS.md, ADRs, CI/release workflow files, docs skeleton | Clean build/test/format/pack locally |
| 1 | Core + generator + REST (rate limiter, errors, discovery, webhooks) | All bot operations generated and unit-tested |
| 2 | Gateway (transport, lifecycle, sharding, typed events) | Fake-server suite green; connects to reference instance |
| 3 | High-level client (entities, cache, event pipeline, WaitFor) | Ping bot works end-to-end |
| 4 | Hosting, observability, AOT verification | Hosted + AOT samples run |
| 5 | API sync automation | Job produces a correct PR on a simulated spec change |
| 6 | Docs site, samples, integration suite | **0.1.0-preview** released |
| 7 | Commands framework | 0.2.0 |
| 8 | Voice feasibility → implementation | 0.3.0 |
| — | API settled, feedback incorporated | 1.0.0 |

## 7. Left to the builder
Exact cache data structures, dispatcher internals, rate-limiter bucket algorithm details, generator
code structure, naming rules beyond the config, test fixture design, DocFX theme — within the
decisions above.

## 8. Calls made without the user (correct if wrong)
- Package prefix `Fluxer.Sdk`; single TFM `net10.0`; scope limited to bot-token operations.
- Generated low-level REST layer is **public** (idiomatic names via config) and versioned like the
  rest of the API; changes surface in sync PRs via PublicAPI diffs.
- Official spec is the build input; reference instance (`fluxer.janha.cz`) is the integration test
  target and a skew signal in sync reports.
- Tooling: Microsoft.OpenApi, ZstdSharp.Port, xUnit v3, Shouldly, Verify, BenchmarkDotNet, DocFX,
  release-please, NuGet Trusted Publishing, GitHub Pages.
- Upstream breaking-change handling (5.2) and version-skew rules (5.2.1).

## 9. Decided by the user
1. **License: MIT.** Upstream spec descriptions are reused as generated XML docs, credited in
   `NOTICE` (source: Fluxer OpenAPI, AGPL-3.0). The committed `specs/` files carry the same notice
   and are not shipped in packages.
2. **Reference instance** `fluxer.janha.cz`: disposable/user-owned. Development and nightly
   integration tests may write inside a dedicated test guild and must clean up after themselves.
   The user supplies the bot token and guild/channel IDs (as local user secrets / CI secrets, never
   committed).
3. **Ownership:** the user's personal GitHub and nuget.org accounts. Account names are filled into
   `Directory.Build.props` (repository URL, authors) when the remote is connected; placeholders until
   then.
