# Fluxer.Sdk.Core

Core primitives for the Fluxer .NET SDK (`Fluxer.Sdk`), a .NET 10 SDK for building bots on the
[Fluxer](https://fluxer.com) chat platform.

## Contents

- `Snowflake`: a strongly typed 64-bit identifier with parsing and formatting.
- `SnowflakeJsonConverter`: System.Text.Json support that reads a snowflake from a JSON string or
  number, writes it as a string, and works for dictionary keys. Trim and AOT compatible.

This package is the foundation the other `Fluxer.Sdk.*` packages build on. Most applications will
reference the higher-level `Fluxer.Sdk` package once it is available instead of this one directly.

## Status

Pre-release. The public API may change until 1.0.

## Links

- Documentation: https://OWNER.github.io/fluxer-dotnet-sdk/
- Source and issues: https://github.com/OWNER/fluxer-dotnet-sdk
- License: MIT
