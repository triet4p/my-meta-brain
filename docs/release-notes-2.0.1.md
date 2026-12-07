# Meta Brain 2.0.1 — release notes

**Status: published as `v2.0.1`.** Download [MetaBrain-CLI-2.0.1.exe](https://github.com/triet4p/my-meta-brain/releases/download/v2.0.1/MetaBrain-CLI-2.0.1.exe) or [MetaBrain-MCP-2.0.1.zip](https://github.com/triet4p/my-meta-brain/releases/download/v2.0.1/MetaBrain-MCP-2.0.1.zip). Both are the frozen candidate `41a122570308`; see the [release record](release-2.0.1.md) for source identity, digests and verification.

## Release scope

Two products, as in every release since 1.2.0 under [CR03](REQUIREMENTS.md#approved-change-record--cr03-2026-11-01): the dedicated **CLI setup** and the standalone **MCP ZIP**. The frozen 1.1.0 WPF Owner UI is not revived, rebuilt, bundled or installed.

2.0.1 is 2.0.0 plus one owner capability — nothing else changed:

- **`skills install`**: install one public agent skill pack (`SKILL.md`) from a GitHub repo's `skills/` folder into a project directory (`metabrain skills install --source github:<owner>/<repo>[@<ref>] --skill <name> --into <dir> [--overwrite true]`). Local-only: no vault, no pipe, no service. Refuses an existing `SKILL.md` without `--overwrite true` and refuses downloads that are not UTF-8 skill files with matching frontmatter. Ships with five workflow skill packs (`metabrain-capture/review/share/recall/maintain`) usable by copy or by this command.
- No vault/workspace/crypto/key/envelope/format change. Membership, zones, grants, tokens, sessions, MCP tools and legacy records keep their existing meaning. The MCP surface is the unchanged 26 tools.

## Installation, upgrade and recovery

Identical mechanics to 2.0.0; the verified 2.0.1 candidate install started locked and uninitialized with no PATH change:

- Fresh install: sibling install/data roots, candidate identity recorded, first start locked and uninitialized, no vault until the owner provisions one explicitly.
- In-place upgrade: a 1.2.0+ installation upgrades by draining/stopping the shared host, replacing application files and keeping the data root, settings, endpoints, vault, workspace, sources, backups and recovery material byte-unchanged.
- A 1.0/1.1 or unknown/mixed installation is refused **before** anything is stopped or changed; install beside it with separate roots and endpoints.
- Uninstall removes application files and preserves the data root. Rollback is a whole-vault restore from a verified encrypted backup; no per-record undo, no in-place binary downgrade.

## MCP protocol and client compatibility

Stdio/JSON-RPC, negotiates `2025-11-25`, `2025-06-18`, `2025-03-26` or `2024-11-05`. The exact 2.0.1 package answered `serverInfo {name: "metabrain-agent", version: "2.0.1"}` with the unchanged 26 tools. Codex CLI `0.164.0` and OMP `18.20.0` remain historical evidence points, not a supported-version range.

## Known limits

- Assets are **unsigned**: SHA-256 checks integrity, not publisher identity. Do not disable SmartScreen, Defender or security policy to install.
- The owner-installed Microsoft Visual C++ v14 x64 Redistributable `14.43.34808` or later remains a separate prerequisite; Meta Brain does not bundle, download or install it.
- 2.0.1 inherits 2.0.0's limits (migration opt-in per D112, no quantitative performance gate per D113). No new benchmark or equivalence claim is made.
