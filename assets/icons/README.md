# Shared Icon Source

These SVGs are the canonical 24×24 outline source set for Qiyu Next. The
current Rust scene contract exposes the corresponding vector path primitive, so
macOS and Windows use the same geometry rather than platform-specific assets.

Current set: music, focus, tasks, today, shelf, mail, play, pause,
previous, next, volume, chevron-down, refresh, copy, pin, trash, external,
plus, bell, sun, settings, wireless, and calendar.

`scripts/validate-icons.py` checks the canonical set, 24×24 view box and
`currentColor` requirement in CI. Native scenes consume the equivalent vector
path primitives so both shells use the same geometry and semantic role.
