# Introduction

Fluxer.Sdk is a .NET 10 SDK for building Fluxer bots, in the spirit of Discord.Net. It aims for
complete coverage of everything a bot token can do: the REST API, the gateway protocol, webhooks
and instance discovery. It works against the official instance and self-hosted ones alike.

The SDK is split into small packages that share one version. Most users install `Fluxer.Sdk`;
the lower-level packages can also be used on their own.

## Packages

| Package | Contents | Status |
|---|---|---|
| `Fluxer.Sdk.Core` | `Snowflake`, `Optional<T>`, permissions, shared enums and flags, CDN and URL helpers, exceptions, instance discovery models, JSON infrastructure. | In development |
| `Fluxer.Sdk.Rest` | HTTP pipeline, rate limiter, generated models and resource clients, webhook client, discovery client. Usable standalone. | Planned |
| `Fluxer.Sdk.Gateway` | Gateway connection, transport, heartbeat, resume and reconnect, shard manager, typed events. Usable standalone. | Planned |
| `Fluxer.Sdk` | The high-level `FluxerClient`: entities, cache, event pipeline, interactivity helpers. | Planned |
| `Fluxer.Sdk.Hosting` | Generic Host and dependency injection integration, options binding, health checks. | Planned |
| `Fluxer.Sdk.Commands` | Text-command framework. | Planned |
| `Fluxer.Sdk.Voice` | Voice audio, pending feasibility. | Planned |

All packages target `net10.0`.
