# 0004. net10.0 only, AOT-first

- Status: Accepted
- Date: 2026-12-11

## Context

The SDK is new, so it has no legacy runtime to support. Retrofitting trimming and Native AOT
compatibility later is costly, mainly because of reflection-based JSON serialization. The gateway
uses `compress=zstd-stream`, and Zstandard is in the base class library only from .NET 11, not .NET 10.

## Decision

- Target `net10.0` only.
- Every `src/` project sets `IsAotCompatible` (and is trimmable) from day one. CI will publish an AOT
  sample bot once samples exist and fail on any trim or AOT warning.
- No reflection-based serialization. JSON uses System.Text.Json source generation with
  `JsonSerializerContext` types, including for generated models.
- Logging uses `LoggerMessage` source generators. Observability is built in: an
  `ActivitySource("Fluxer.Sdk")` and a `Meter("Fluxer.Sdk")`.
- Zstandard on `net10.0` comes from the managed package ZstdSharp.Port. The dependency can be dropped
  when the SDK moves to a target that has the in-box implementation.

## Consequences

- Users can publish trimmed and Native AOT bots without workarounds.
- Contributors must avoid reflection, dynamic code generation and open-ended generics over
  unknown types. This constrains library and design choices.
- Applications on older runtimes cannot use the SDK.
- A managed zstd dependency is carried until a later .NET target replaces it.
