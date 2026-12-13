# Request for Comments and ADRs

Qiyu Next uses RFCs for proposals that change a shared contract, native window
behavior, security boundary, release process, or cross-platform architecture.

## Lifecycle

1. Open a discussion or issue with the problem and constraints.
2. Create `docs/rfc/NNNN-short-title.md` using the template below.
3. Review for at least one public review window and address objections.
4. A maintainer records `Accepted`, `Rejected`, or `Withdrawn`.
5. If accepted and architectural, add a short ADR under `docs/adr/`.

## Template

```markdown
# RFC NNNN: Title

Status: Proposed
Owner: @handle

## Problem

## Constraints and non-goals

## Proposal

## Alternatives and trade-offs

## Security, privacy, and accessibility

## Verification plan

## Rollout and rollback
```

Use [`RFC-0001-NATIVE-DUAL-SHELL.md`](RFC-0001-NATIVE-DUAL-SHELL.md) as an
example. RFCs are not needed for a local bug fix or a platform-only refactor
that does not alter a shared contract.
