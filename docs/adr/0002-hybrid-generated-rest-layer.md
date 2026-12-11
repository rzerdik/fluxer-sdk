# 0002. Hybrid generated REST layer

- Status: Accepted
- Date: 2026-12-11

## Context

Fluxer publishes an OpenAPI 3.1 spec (465 operations, 781 schemas, about 150 operations usable with
a bot token). The gateway events are not in the spec; the upstream docs are their source of truth.
The SDK needs full REST coverage that stays in sync with upstream, and a pleasant, idiomatic
high-level API.

Approaches considered:

| | Approach | Trade-off |
|---|---|---|
| A | Generate the whole SDK with Kiota or NSwag | Full coverage and auto-sync, but a clumsy machine-made API. Every upstream change is a breaking change, and hand wrapping would be needed anyway. |
| B | Hand-write everything, use the spec only for drift detection | Best API, but slowest to full coverage. Sync PRs would carry only a report. |
| C | Hybrid | Our own generator turns the committed spec into a clean low-level REST layer. The high-level layer is hand-written. Upfront cost is the generator. |

## Decision

Approach C, chosen by the user.

- `tools/Fluxer.Sdk.Generator` (built on `Microsoft.OpenApi` v2+) reads `specs/openapi.json` and
  `specs/generator.json` and writes committed `*.g.cs` files under `src/Fluxer.Sdk.Rest/Generated/`.
- It selects bot-token operations plus the unauthenticated webhook, instance and gateway operations.
- Output is idiomatic: PascalCase names, resource clients per tag, `Snowflake`, extensible enum
  structs, `Optional<T?>` for PATCH fields, `sealed record` models with an `ExtensionData` bag, and
  an STJ source-generated context. Unmappable shapes fall back to `JsonElement` and are listed in a
  report.
- The generated layer is public and versioned like the rest of the API.
- Gateway dispatch types are generated from the hand-maintained `specs/gateway-events.json`.
- The client, entities, cache, event pipeline and gateway connection are hand-written.
- Generated files are committed, never hand-edited, and covered by snapshot tests against a small
  fixture spec.

## Consequences

- Sync PRs carry real code plus a report; compile and test failures point at the hand-written
  follow-ups.
- Every upstream change is reviewable as a diff of generated code.
- We own and maintain a generator, which is the upfront cost.
- Naming quality depends on the generator config (rename map), which needs occasional curation.
