# 0004 - Frozen exercise files are moved, never edited

Status: accepted

## Context
Files marked `// WARN: Should not be changed during the exercise` must keep their content, but the split into projects requires them to live elsewhere.

## Decision
Move them with `git mv`, keep namespaces and content byte-for-byte. The one exception is `NotificationService` visibility (`public` to `internal`), documented in `youness-notes.md`.

## Consequences
- History follows the files and the diff stays reviewable.
- Reverting is a single `git mv` plus the project references.
