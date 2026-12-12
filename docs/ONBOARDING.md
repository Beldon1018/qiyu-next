# First Run and Permissions

The onboarding window appears once on first launch and can be reopened by
removing the completion flag during development.

It explains:

- the native desktop island concept
- macOS and Windows parity
- keyboard and accessibility support
- the permission policy

This build does not request Accessibility, Notifications, or Microphone access
during onboarding. Permission prompts must be tied to a concrete feature and
shown only after the user explicitly enables that feature. This prevents empty
permission loops and startup restarts.

Onboarding completion is persisted by the platform settings store. Smoke and
visual capture modes do not automatically show the live onboarding window; they
use deterministic structural captures instead.
