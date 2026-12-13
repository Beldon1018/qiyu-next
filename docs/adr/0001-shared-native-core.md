# ADR 0001: Shared Native Core

Status: Accepted

## Context

The island needs native window behavior, low-level hit testing, and platform
media integrations on both macOS and Windows. Duplicating geometry and product
state in each shell would drift.

## Decision

Use Rust for the platform-neutral state, scene, placement, motion, and protocol
contracts. Keep AppKit and WPF/Win32 shells responsible for native lifecycle,
window composition, input, and system APIs. Both shells consume versioned JSON
through the C ABI.

## Consequences

The project accepts two UI shells and a generated cross-language bridge in
exchange for testable shared behavior. The C ABI must remain versioned and all
FFI entry points must have ownership and null-pointer tests.
