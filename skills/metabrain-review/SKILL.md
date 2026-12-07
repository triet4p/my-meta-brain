---
name: metabrain-review
description: Review AI proposals and annotation suggestions in Meta Brain — read exactly what was filed, publish or reject with reasons, retry safely after crashes.
---

# Review without laundering authorship

Agents propose; they never write knowledge. Approving never relabels AI-written content as user-written.

## Workflow: knowledge proposals

1. `owner proposal-list`, then `owner proposal-read --expected-revision <rev>` — read exactly the filed revision.
2. Approve: `owner proposal-publish --expected-revision <rev>` (you may edit content first; author/evidence stay as filed).
3. Reject: `owner proposal-reject --reason "..."` — the pinned subject is untouched.
4. Interrupted mid-review: repeat the identical call. Same content resumes; it never duplicates.

## Workflow: annotation suggestions

1. `owner cognitive-annotation-read` the pending suggestion pinned to its live anchor.
2. Accept: `owner cognitive-annotation-accept --expected-revision <rev>`.
3. Reject: `owner cognitive-annotation-reject --reason "..."` — a reason is required.
4. Fix a label: `owner cognitive-annotation-correct` appends history; the past is never rewritten.

## Rules

- Wrong revision on publish/accept: refused, never overwritten. Re-read, then act.
- Rejection of a revise-proposal never touches the subject record.
- A question is closed only by `lifecycle-question-resolve` with a reason — an AI answer never closes it.

## Reference

- Full flow: https://triet4p.github.io/my-meta-brain/stage-2.html
- Commands: https://triet4p.github.io/my-meta-brain/commands.html#proposal
