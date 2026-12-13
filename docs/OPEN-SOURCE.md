# Open-source Plan

## Independence

This repository must remain usable without the old Qiyu/Jarvis source tree. It
must publish its own:

- package identifiers
- executable names
- data directory
- update channel
- issue templates
- release history
- contributor documentation

## Clean-room implementation

Use behavior specifications, screenshots, and acceptance tests as references.
Do not copy files, source fragments, comments, or generated assets from the old
project unless the license and attribution decision is explicitly documented.
The deterministic Cargo SBOM and `cargo-deny` license policy are documented in
[`SUPPLY-CHAIN.md`](SUPPLY-CHAIN.md).

## Contribution rules

- Core logic belongs in `qiyu-core`
- Native integrations belong in the platform shell or a future platform crate
- New product geometry requires a shared token or core layout change
- New visual behavior requires a visual-parity fixture
- New platform capability requires a documented ABI or command contract
- Do not add AI agent pages or a plugin marketplace to the core product

## License

The project is dual-licensed under MIT OR Apache-2.0. Contributors must have the
right to submit their changes. A DCO or CLA decision is still pending before
public launch.
