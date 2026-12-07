---
name: metabrain-recall
description: Recall from Meta Brain honestly — literal-first hybrid search, owner-ranked suggestions, verbatim context packs, and labels on exact passages.
---

# Recall ranks; it never rewrites

Search answers what matches and how fresh it is. Stale is reported as stale; gaps get gap notices, never invented text.

## Workflow: find

1. `metabrain search "exact phrase"` for literal hits; plain questions run hybrid (literal first, semantic neighbours after, current revisions before retained ones).
2. `owner index-status`; if stale, `owner index-rebuild`, then search again. Never trust answers from a stale index.
3. Tune suggestion rank without touching content: `owner recall-apply --act pin|demote|archive`, inspect with `owner recall-read`.

## Workflow: carry context elsewhere

1. Pin exact files/passages: `owner workspace-context-pack-preview` verifies digests at frozen revisions and refuses on mismatch.
2. `owner workspace-context-pack-approve` for the agent's frozen pack. Missing pieces arrive as gap notices (citation + reason).

## Workflow: label passages

1. `owner workspace-anchor-create` pins file + live revision + byte span + digest.
2. `owner cognitive-annotation-create` tags the anchor; AI suggestions wait pending for `owner cognitive-annotation-accept/reject`.

## Rules

- A quoted-phrase query abstains the semantic channel — near-matches must not outrank your exact words.
- Current beats retained; retained literal still beats any semantic neighbour.
- An anchor on a changed revision goes stale; it is never rebound to new text.

## Reference

- Full flow: https://triet4p.github.io/my-meta-brain/stage-4.html
- Commands: https://triet4p.github.io/my-meta-brain/commands.html#search
