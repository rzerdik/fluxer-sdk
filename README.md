# Fluxer.Sdk

A modern .NET 10 SDK for building bots on [Fluxer](https://fluxer.com), the self-hostable chat
platform. It will cover the REST API, the gateway and webhooks behind a familiar high-level client,
and is designed for Native AOT compatibility and Generic Host integration.

[![CI](https://github.com/OWNER/fluxer-dotnet-sdk/actions/workflows/ci.yml/badge.svg)](https://github.com/OWNER/fluxer-dotnet-sdk/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/Fluxer.Sdk.svg)](https://www.nuget.org/packages/Fluxer.Sdk)
[![Docs](https://img.shields.io/badge/docs-GitHub%20Pages-blue)](https://OWNER.github.io/fluxer-dotnet-sdk/)

## Status

Pre-release, under active development. Nothing is published to NuGet yet and the public API will
change until 1.0.

## Packages

| Package | Purpose | Status |
|---|---|---|
| `Fluxer.Sdk.Core` | `Snowflake` and shared primitives, JSON infrastructure. | In development |
| `Fluxer.Sdk.Rest` | HTTP pipeline, rate limiter, generated REST clients, webhooks. | Planned |
| `Fluxer.Sdk.Gateway` | Gateway connection, sharding, typed events. | Planned |
| `Fluxer.Sdk` | High-level `FluxerClient`: entities, cache, event pipeline. | Planned |
| `Fluxer.Sdk.Hosting` | Generic Host and dependency injection integration. | Planned |
| `Fluxer.Sdk.Commands` | Text-command framework. | Planned |
| `Fluxer.Sdk.Voice` | Voice audio. | Planned |

## Quick start

> **Planned API (not yet available).** This is the intended shape of the high-level client; it does
> not compile against the current packages.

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

## Documentation and contributing

- [Documentation site](docs/index.md) (source in [`docs/`](docs))
- [Contributing](CONTRIBUTING.md) and [AGENTS.md](AGENTS.md) for build commands and standards
- [Security policy](SECURITY.md) and [Code of Conduct](CODE_OF_CONDUCT.md)
- [License](LICENSE) (MIT)
