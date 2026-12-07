# Meta Brain skills for projects

Agent-readable workflow packs distilled from the documented flows. Each skill generalizes one business workflow into an ordered command sequence with refusal handling — copy one skill folder into any project's skills directory and it works wherever the Meta Brain CLI is installed.

| Skill | Workflow | Source flow |
| --- | --- | --- |
| `metabrain-capture` | Enroll sources cleanly: preview → sign → fingerprint → consent → refresh | [Stage 3](../docs/site/articles/stage-3.html) |
| `metabrain-review` | Review proposals and suggestions without laundering authorship | [Stage 2](../docs/site/articles/stage-2.html) |
| `metabrain-share` | Share with agents under explicit frozen scope | [Stage 1](../docs/site/articles/stage-1.html) |
| `metabrain-recall` | Honest hybrid recall, pins, verbatim context packs | [Stage 4](../docs/site/articles/stage-4.html) |
| `metabrain-maintain` | Sealed backups, true deletion, lossless upgrades | [Stage 5](../docs/site/articles/stage-5.html) |

## Install into a project

From any machine with the Meta Brain CLI (no vault or service needed):

```text
metabrain skills install --source github:triet4p/my-meta-brain --skill metabrain-capture --into <project-skills-dir>
```

Omit `@<ref>` to take `main`; pass `--overwrite true` to replace an existing install. The download must be a UTF-8 `SKILL.md` whose frontmatter names the requested skill, otherwise nothing is written.

Manual copy (no network): copy one skill folder, preserving its name, into the target project's skills directory.
