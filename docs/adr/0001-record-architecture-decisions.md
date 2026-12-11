# 0001. Record architecture decisions

- Status: Accepted
- Date: 2026-12-11

## Context

The SDK is built by a small team with coding agents. Design choices (generator, package layout,
AOT, upstream-change handling) are easy to lose or re-litigate when the reasoning lives only in a
spec or a chat. Contributors and agents need to see why the SDK is shaped as it is.

## Decision

Significant decisions are recorded as Architecture Decision Records in `docs/adr/`, one Markdown
file per decision, named `NNNN-short-title.md` with a zero-padded sequence number.

- Format: Status, Context, Decision, Consequences. At most one page.
- Status is one of `Proposed`, `Accepted`, `Deprecated` or `Superseded by NNNN`.
- Accepted ADRs are not rewritten. A changed decision gets a new ADR that supersedes the old one.
- The index and template live in [README.md](README.md).
- A decision is significant if reversing it would change the public API, the package layout, the
  build or release process, or the supported platforms.

## Consequences

- The reasoning behind the design stays in the repository, next to the code.
- Agents can read the ADRs before changing structure, which reduces accidental reversals.
- Authors pay a small cost: a short document per significant decision, reviewed in the same pull
  request as the change.
