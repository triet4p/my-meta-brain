---
name: metabrain-share
description: Share vault knowledge with agents under explicit scope — publish a content-free catalog, preview requests, approve narrowed, redeem once, revoke on demand.
---

# Share scope, never data, by default

Agents start with zero rights. Sharing means approving a frozen scope (resources + revisions + operations + expiry), never the vault itself.

## Workflow: memory scope

1. `owner catalog-publish` — public triplets only (ID, label, description). No bodies, no paths.
2. The agent files a request. Inspect the real content: `owner request-preview`.
3. Approve narrowed: `owner request-approve` with fewer resources/operations and a shorter expiry than asked — never more.
4. The raw token goes to a DPAPI handoff file; the agent redeems once for a session.
5. Done or suspicious: `owner revoke-session`. Locking the vault kills every session immediately.

## Workflow: folder / context-pack / purpose recall

Same preview → narrow → approve / reject → grants → revoke order:

- Folders: `owner workspace-share-preview` → `owner workspace-share-approve` → `owner workspace-share-revoke`.
- Context packs: `owner workspace-context-pack-preview` → `owner workspace-context-pack-approve` → `owner workspace-context-pack-revoke`.
- Purpose-bound recall: `owner workspace-agent-recall-preview` → `owner workspace-agent-recall-approve` → `owner workspace-agent-recall-revoke`.

## Rules

- A request is not a right. Preview binds policy generation + unlock epoch; stale previews refuse.
- Added members or new revisions never join a frozen scope silently.
- Lock and expiry are enforcement points, not courtesy notices.

## Reference

- Full flow: https://triet4p.github.io/my-meta-brain/stage-1.html
- Commands: https://triet4p.github.io/my-meta-brain/commands.html#share
