---
name: metabrain-capture
description: Enroll outside sources into Meta Brain cleanly — preview, sign, fingerprint, consent to reads, and monitor. Use when bringing chat logs, note folders, or research text into the vault.
---

# Capture sources without smuggling

Enrolling introduces a source (identity + fingerprint). It never means consenting to periodic reads — that is a separate explicit act.

## Workflow

1. Unlock the vault (`owner unlock`). Confirm `owner status` shows `unlocked`.
2. Folders: run `owner source-folder-enroll` with `--root` and `--include`. Read the returned preview sheet (names only, no content is opened).
3. If the preview is right, confirm `ENROLL` with the preview code. A single changed file invalidates the preview — start over, never force it.
4. Consent to periodic reads: `owner source-folder-refresh-optin`. Single files: `owner source-enroll`, then `owner source-refresh-optin`.
5. Read now with `owner source-refresh`, or let the background pass work. Watch with `owner source-status` / `owner source-list`.
6. Pause with `owner source-pause`, drop with `owner source-revoke` (revoke stops the schedule before stamping).

## Refusals are answers

- `source_folder_preview_stale` — the folder changed between preview and confirm. Preview again.
- `source_folder_reparse_point` / `source_folder_outside_root` — a symlink boundary. Remove the link or narrow the root.
- `skipped_not_opted_in` — enrolled but never consented. Opt in explicitly.
- `vault_locked` — unlock first. Nothing reads while locked.

## Research text

`owner research-capture` saves pasted text verbatim before any structuring; missing title/URL/author stay unknown, never inferred. Read back with `owner research-read`.

## Reference

- Full flow: https://triet4p.github.io/my-meta-brain/stage-3.html
- Commands: https://triet4p.github.io/my-meta-brain/commands.html#source
