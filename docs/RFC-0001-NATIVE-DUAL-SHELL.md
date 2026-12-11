# RFC 0001: Native Dual-Shell Foundation

Status: Accepted

## Decision

Use a shared Rust core with two native shells:

- macOS: Swift 6, AppKit window shell, SwiftUI/custom drawing for product UI
- Windows: C#/.NET 8, WPF, Win32 interop for transparent island behavior

## Why

The product is an always-on-top desktop island with non-standard window
behavior, long-term native integration requirements, and a need for a distinct
visual identity. A single web-view shell would reduce UI code but would still
require native window plugins and would make high-fidelity platform behavior
harder to maintain.

The project accepts the cost of two UI shells in exchange for native behavior
and long-term control.

## Trade-off

Two shells can drift visually. The project mitigates this with shared design
tokens, a shared Rust layout scene, and visual regression fixtures. If literal
pixel identity becomes a hard requirement, this RFC must be revisited in favor
of a single shared renderer.
