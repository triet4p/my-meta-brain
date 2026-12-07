---
name: metabrain-maintain
description: Keep a Meta Brain vault healthy — sealed backups, true deletion with a purge ledger, lossless upgrades with rollback, and health checks.
---

# Back up first, truly delete later

Golden rule: preview before doing; a backup from before a purge still holds that moment's bytes.

## Workflow: backup and restore

1. `owner backup` — one sealed file, openable with your passphrase or recovery code. An undecryptable record refuses the whole backup.
2. `owner restore` — reproduces IDs, zones, revisions and relations, but never live authority (no grants, no sessions, used tokens stay used).
3. `owner export` carries the vault away through a separate checked path.

## Workflow: true deletion

1. `owner purge-preview` — see exactly what goes.
2. `owner purge-confirm` — the ID enters the purge ledger forever: never re-enrollable, never resurrectable via restore.
3. Interrupted: `owner purge-resume`. Burial (tombstone) is not purge; revoke is not purge.

## Workflow: upgrade and health

1. `owner upgrade` — rewrites only older schemas, keeps every identity and revision, encrypted rollback point first.
2. Trouble: `owner rollback`. Then `owner health`, `owner audit`, `owner diagnostics` (code plus offset, never transcript).

## Rules

- Restores never inherit sessions, grants or redeemable tokens.
- Nothing resurrects a purged ID — not re-enroll, not re-import, not restore.
- Locking is always safe mid-operation: checkpoints freeze, buffers are wiped.

## Reference

- Full flow: https://triet4p.github.io/my-meta-brain/stage-5.html
- Commands: https://triet4p.github.io/my-meta-brain/commands.html#ops
