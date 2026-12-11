# 0005. Upstream change and version-skew policy

- Status: Accepted
- Date: 2026-12-11

## Context

The generated REST layer follows an upstream API that changes often. Official and self-hosted
instances run different versions: the reference instance lacks 6 operations and differs in 84
schemas compared with the official one. The SDK needs rules for removed or renamed upstream API and
for talking to instances older or newer than the spec.

## Decision

Upstream changes:

- The generator is stateless. `PublicAPI.Shipped.txt` is the memory of what has shipped.
- When a sync PR removes or renames shipped API, the reviewer (human or agent) either adds a
  `deprecations` entry in `specs/generator.json`, and the generator emits an `[Obsolete]` alias
  until the next major version, or accepts the break.
- Pre-1.0 breaks are allowed and called out in the CHANGELOG. After 1.0, an unshimmable break
  requires a major bump.
- Sync PRs use `feat(api):` or `feat(api)!:` titles so release-please versions them correctly.

Version skew:

- No minimum server version is enforced. The SDK targets the newest official spec.
- Deserialization is tolerant: no `[JsonRequired]` or `required` on response models. Spec-required
  fields map to non-nullable types, and a value an older server omits stays at its default. Unknown
  fields and enum values are preserved.
- An operation missing on an instance fails with `FluxerNotFoundException`. Its message hints at
  version skew and includes the instance version from discovery. There is no per-operation version
  metadata.

Automation: a daily `api-sync` job fetches the official and reference-instance specs and the
upstream gateway docs, normalizes and diffs them, regenerates code, builds, tests and runs the
PublicAPI diff. It opens or updates a single PR (`automation/api-sync`, label `api-sync`) with the
report as its body, as a draft if build or tests fail.

## Consequences

- Upstream drift is visible as a reviewed diff instead of a surprise at runtime.
- Deprecation shims are opt-in, so maintainers choose between compatibility and a clean API.
- Bots keep working against older or newer instances at the cost of weaker compile-time guarantees:
  a missing field is a default value, not an error.
- Some skew failures surface only as a `FluxerNotFoundException` at call time.
