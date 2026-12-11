# 0003. Package layout and naming

- Status: Accepted
- Date: 2026-12-11

## Context

Users want to install one package for a typical bot, while some want only REST or only the gateway.
The NuGet id `Fluxer.Net` is already taken by another project, so the SDK needs a different prefix.
Multi-targeting and per-package versions add release and compatibility cost.

## Decision

- Package prefix is `Fluxer.Sdk`. The root namespace of `Fluxer.Sdk.Core` is `Fluxer.Sdk`.
- Packages:
  - `Fluxer.Sdk.Core`: `Snowflake`, `Optional<T>`, permissions, shared enums, CDN helpers,
    exceptions, discovery models, JSON infrastructure.
  - `Fluxer.Sdk.Rest`: HTTP pipeline, rate limiter, generated models and resource clients, webhook
    client, discovery client. Usable standalone.
  - `Fluxer.Sdk.Gateway`: connection, zstd transport, heartbeat/resume/reconnect, sharding, typed
    events. Usable standalone.
  - `Fluxer.Sdk`: high-level `FluxerClient` with entities, cache and event pipeline. The package
    most users install.
  - `Fluxer.Sdk.Hosting`: Generic Host and DI integration.
  - `Fluxer.Sdk.Commands` and `Fluxer.Sdk.Voice`: later milestones.
- Single target framework `net10.0` (see [0004](0004-net10-aot-first.md)).
- All packages share one version, defined once as `<Version>` in the root `Directory.Build.props`.
  Releases are SemVer, with `0.x` previews until the public API settles.
- Scope is limited to bot-token operations.

## Consequences

- The `Fluxer.Sdk` prefix is unambiguous on NuGet and does not clash with `Fluxer.Net`.
- Standalone Rest and Gateway packages keep dependency footprints small for advanced users.
- One shared version means a release bumps every package, even unchanged ones. This is accepted in
  exchange for a simple compatibility story: all packages of one version work together.
- Single TFM keeps the build and test matrix small, at the cost of excluding older runtimes.
