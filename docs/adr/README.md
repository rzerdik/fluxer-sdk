# Architecture decision records

Significant design decisions for the SDK, and why they were made. See
[0001](0001-record-architecture-decisions.md) for the process.

| ADR | Title | Status | Date |
|---|---|---|---|
| [0001](0001-record-architecture-decisions.md) | Record architecture decisions | Accepted | 2026-12-11 |
| [0002](0002-hybrid-generated-rest-layer.md) | Hybrid generated REST layer | Accepted | 2026-12-11 |
| [0003](0003-package-layout-and-naming.md) | Package layout and naming | Accepted | 2026-12-11 |
| [0004](0004-net10-aot-first.md) | net10.0 only, AOT-first | Accepted | 2026-12-11 |
| [0005](0005-upstream-change-and-version-skew-policy.md) | Upstream change and version-skew policy | Accepted | 2026-12-11 |

## Template

Copy to `docs/adr/NNNN-short-title.md`, use the next free number, keep it to one page, and add a row
to the table above.

```markdown
# NNNN. Title

- Status: Proposed | Accepted | Deprecated | Superseded by NNNN
- Date: YYYY-MM-DD

## Context

The forces at play and the alternatives considered.

## Decision

What we decided, stated in the active voice.

## Consequences

What becomes easier, what becomes harder, and what we accept.
```
