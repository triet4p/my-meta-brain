# Meta Brain — release and compatibility contract

## Product and support matrix for 2.0.1 (published `v2.0.1`)

2.0.1 is 2.0.0 plus the owner `skills install` command and its five workflow skill packs; no other product change. For internal candidate names, digests, inputs and verification, see the [2.0.1 release record](release-2.0.1.md). Install/upgrade never migrates or resets the vault.

| Product | Public download | Entry and lifecycle |
| --- | --- | --- |
| CLI | [MetaBrain-CLI-2.0.1.exe](https://github.com/triet4p/my-meta-brain/releases/download/v2.0.1/MetaBrain-CLI-2.0.1.exe) | Dedicated Windows x64 setup. Installs `cli/MetaBrain.Cli.exe` plus the byte-identical native `cli/metabrain.exe` (workspace-first default), the shared `service/`, `installer/` and `install-state.json`; registers the CLI component only. `--add-to-path` remains an explicit opt-in; a new shell is required and uninstall removes only the entry this installation added. Carries `owner skills install` / `metabrain skills install` for public agent skill packs (local-only, no vault or service). |
| MCP Server | [MetaBrain-MCP-2.0.1.zip](https://github.com/triet4p/my-meta-brain/releases/download/v2.0.1/MetaBrain-MCP-2.0.1.zip) | Standalone self-contained ZIP with `mcp/MetaBrain.Mcp.exe`, shared `service/`, `package-manifest.json`, `LICENSE`, `RELEASE-NOTES.txt`, `THIRD-PARTY-NOTICES.txt` and dependency license texts. Stdio/JSON-RPC; exactly one of `--data-root <owner data root>` or `--config <service-settings.json>`; the unchanged 26 tools, no owner workspace search. |
| Document surface | no separate product asset | The existing optional foreground document preview/edit bridge remains compiled into the CLI/shared runtime; no new browser product, web console, WPF build or installer. |
| Owner UI | none in 2.0.1 | The 1.1.0 WPF product stays frozen and unchanged; `owner-ui` is refused and no old-UI/new-runtime compatibility is claimed. |

## Product and support matrix for 2.0.0 (published `v2.0.0`)

2.0.0 is the approved G2 default/API cutover: the same two CR03 products — a dedicated CLI setup and a standalone MCP ZIP — with no WPF/UI installer or separate document product. For internal candidate names, digests, inputs and verification, see the [2.0.0 release record](release-2.0.0.md). [`v2.0.0`](https://github.com/triet4p/my-meta-brain/releases/tag/v2.0.0) was published on 2026-11-22 (release id `454321658`). Install/upgrade never migrates or resets the vault; see [OPERATIONS §2](OPERATIONS.md#2-install) and the [migration guide](migration-2.0.0.md) for the workspace default and optional user-PATH registration.

| Product | Public download | Entry and lifecycle |
| --- | --- | --- |
| CLI | [MetaBrain-CLI-2.0.0.exe](https://github.com/triet4p/my-meta-brain/releases/download/v2.0.0/MetaBrain-CLI-2.0.0.exe) | Dedicated Windows x64 setup. Installs `cli/MetaBrain.Cli.exe` plus the byte-identical native `cli/metabrain.exe` (workspace-first default), the shared `service/`, `installer/` and `install-state.json`; registers the CLI component only. `--add-to-path` is an explicit opt-in to add only this installation's `cli` directory to the owner's own user PATH; a new shell is required and uninstall removes only an owned entry. |
| MCP Server | [MetaBrain-MCP-2.0.0.zip](https://github.com/triet4p/my-meta-brain/releases/download/v2.0.0/MetaBrain-MCP-2.0.0.zip) | Standalone self-contained ZIP with `mcp/MetaBrain.Mcp.exe`, shared `service/`, `package-manifest.json`, `LICENSE`, `RELEASE-NOTES.txt`, `THIRD-PARTY-NOTICES.txt` and dependency license texts. Stdio/JSON-RPC; exactly one of `--data-root <owner data root>` or `--config <service-settings.json>`; 26 inherited tools, no owner workspace search. |
| Document surface | no separate product asset | The existing optional foreground document preview/edit bridge remains compiled into the CLI/shared runtime; no new browser product, web console, WPF build or installer. |
| Owner UI | none in 2.0 | The 1.1.0 WPF product stays frozen and unchanged; `owner-ui` is refused and no old-UI/new-runtime compatibility is claimed. |

## Product and support matrix for 1.8.0 (published `v1.8.0`)

[`v1.8.0`](https://github.com/triet4p/my-meta-brain/releases/tag/v1.8.0) was published on 2026-11-20 (release id `452370096`). It ships the [MetaBrain-CLI-1.8.0.exe](https://github.com/triet4p/my-meta-brain/releases/download/v1.8.0/MetaBrain-CLI-1.8.0.exe) setup and the standalone [MetaBrain-MCP-1.8.0.zip](https://github.com/triet4p/my-meta-brain/releases/download/v1.8.0/MetaBrain-MCP-1.8.0.zip), with no separate UI or document product. Internal candidate identity and asset digests are in the [1.8.0 release record](release-1.8.0.md). Install/upgrade never migrates or resets the vault; see the [migration guide](migration-1.8.0.md) for the opt-in contract, compatibility, D113 limits and deferred G2 removals. No feature is removed in 1.x, and no installed-host upgrade was performed for that candidate.

## Product and support matrix for 1.7.0 (published `v1.7.0`)

**Published state:** the exact reviewed 1.7.0 packages under candidate `20af9d477aba` were checkpointed at `fd8ad2f7d150f3f0cfd893ec51ad76158b0f860e` and published on 2026-11-18 as [GitHub Release `v1.7.0`](https://github.com/triet4p/my-meta-brain/releases/tag/v1.7.0) (id `449509004`, not draft/prerelease, Latest) with five byte-exact assets; the [public site](https://triet4p.github.io/my-meta-brain/) was originally published at `gh-pages ebf5f9f…` and now serves the corrected status text deployed at `gh-pages 05c4b0cff402d5a0c6709d13f2e37f53d75d8d77`. 1.7.0 is the latest published CLI + MCP release. `S17-PUBLIC-C1` R1 was FAIL on stale live text (historical); R2 returned **PASS** with no actionable findings. Sprint 17 Complete is Main-owned and not claimed here. See `docs/release-1.7.0.md`, `artifacts/sprint-17/publication/S17-PUBLISH-P1.md`, `artifacts/sprint-17/reviews/S17-PUBLIC-C1-R2.md` and `artifacts/sprint-17/publication/S17-PUBLIC-FIX-DEPLOY-C1.md` for exact identities, hashes and links.

| Product | Published version / asset | Entry and lifecycle |
| --- | --- | --- |
| CLI | `1.7.0`; public download [MetaBrain-CLI-1.7.0.exe](https://github.com/triet4p/my-meta-brain/releases/download/v1.7.0/MetaBrain-CLI-1.7.0.exe); candidate filename stays provenance-bound in the manifest | Dedicated Windows x64 setup EXE for `cli/MetaBrain.Cli.exe` and the shared runtime. It registers only the CLI component. Candidate identity, size and SHA-256 are verified; published byte-for-byte as `v1.7.0` on 2026-11-18. |
| MCP Server | `1.7.0`; public download [MetaBrain-MCP-1.7.0.zip](https://github.com/triet4p/my-meta-brain/releases/download/v1.7.0/MetaBrain-MCP-1.7.0.zip); candidate filename stays provenance-bound in the manifest | Standalone self-contained ZIP with `mcp/MetaBrain.Mcp.exe`, shared `service/`, package manifest, project license, release notes, third-party notices and dependency license texts. Stdio/JSON-RPC; exactly one of `--data-root <owner data root>` or `--config <service-settings.json>`. Candidate identity, size and SHA-256 are verified; published byte-for-byte as `v1.7.0` on 2026-11-18. |
| Document surface | no separate product asset | The existing optional document preview/edit bridge remains in the CLI/shared runtime; no new browser product, owner web console, WPF build or installer is planned. |
| Owner UI | none in 1.7 | The WPF 1.1.0 product remains frozen and unchanged; no compatibility with the 1.7 runtime/data is claimed. |

**Workspace sharing and context contract:** the T5 MCP additions are versioned agent tools, not
owner authority. A folder request and its status expose only a non-authoritative receipt; owner
review of that request does not grant access. The owner separately approves an exact D108 folder
snapshot for file reads. D111 cognitive, hybrid and relation recall requires its own grant and
independent operation selection. D110 context packs return the selected, pinned, budget-fitting
verbatim entries and scoped accepted/current relation paths; source reads and pending proposals
still require their own grants. None of these operations exposes the vault key, grants owner
authority or implies provider egress. This is the contract scope; the changed sharing/context
paths were also exercised on the exact 1.7.0 package with synthetic fixtures, but not through a
normal model-backed client.

**MCP protocol and client compatibility:** the package is a stdio JSON-RPC server. It negotiates
an offered MCP protocol revision when one of `2025-11-25`, `2025-06-18`, `2025-03-26` or
`2024-11-05` is offered; an unknown or absent offer falls back to `2025-11-25`. Sprint 17 T5
reviewed normal-client evidence observed Codex CLI `0.164.0` and OMP `18.20.0`. These are
evidence points for the reviewed T5 source only, not a minimum/maximum client range, a separate
SDK certification or exact-package normal-client proof. The exact 1.7.0 package negotiated `2025-11-25` and `2025-06-18` with `serverInfo 1.7.0`; T5 client observations remain source-only evidence. There is no bundled client SDK.

**Compatibility and recovery boundary:** the existing installer transition logic supports the
CLI/MCP component model from 1.2.0 onward and refuses pre-1.2, unknown/mixed or conflicting
shared-runtime installations before changing files. Intended 1.7.0 upgrade from 1.2.0–1.6.0 is
in-place over the existing install root with the same owner data root, settings and endpoints;
the exact packaged 1.6.0 → 1.7.0 upgrade, refusal and recovery path was exercised in an isolated
synthetic fixture: only the ownership marker changed, settings/endpoints were byte-identical, the
host restarted locked, and passphrase plus recovery-key access preserved the vault bytes.
Before any downgrade, stop and lock the service and make and verify an encrypted owner backup;
older releases cannot be assumed to understand newer grant records. Never reset, migrate or
overwrite a vault as a rollback shortcut.

The intended product boundary is self-contained Windows x64 on operating systems supported by
.NET 10 at publication time; SKU-by-SKU testing is not implied. The owner-installed Microsoft
Visual C++ v14 x64 Redistributable `14.43.34808` or later remains a separate prerequisite and is
not downloaded, bundled or installed by Meta Brain. The assets are unsigned: SHA-256 checks
integrity, not publisher identity. The project license remains MIT, `Copyright (c) 2026 triet4p`;
the exact candidate manifest carries the dependency/license/provenance inventory and both asset
hashes, recorded in `docs/release-1.7.0.md`.

**Historical Sprint 10 baseline:** The original 1.0.0 release/install/site contract does not change product behavior or re-run Sprint 9 acceptance. The release matrices above and below state their own version boundaries. Requirements remain binding; proposed implementation choices are identified explicitly and unverified prerequisites remain unverified. Product versions, signing claims, release assets, publication and support status must never be inferred from a plan or from the old S9 bundle.

**Version boundary (CR03, 2026-11-01):** This remains the historical 1.0.0/Sprint 10 contract; its three-product/WPF rules do not mandate future UI installers. From Sprint 12/1.2.0 onward, the owner-approved [CR03](REQUIREMENTS.md#approved-change-record--cr03-2026-11-01) and [roadmap release contract](ROADMAP-2.0.md#7-definition-of-release-mỗi-sprint) require a CLI installer + MCP ZIP, with document-browser assets bundled from Sprint 13. Preserve old downloads, bytes, acceptance and component/data ownership; prove safe legacy-UI transition or explicit refusal/remediation before upgrading the shared runtime. No implementation or publication is authorized here.

**Future transition clarification (D090):** For 1.2, refuse a 1.1 WPF or unknown/mixed installation before stopping or changing files; recommend separate installation, data root and endpoints, with no live shared data root or competing writers. Independently refuse mismatched wire/version endpoints before private operations, including manually mixed binaries. A separately confirmed owner transition requires proof of preserved components/data. See [workspace specification](META-BRAIN.md#134-approved-workspace-contract--d090); this is a future requirement, not evidence that the historical installer implements it.

## Product and support matrix for 1.6.0 (S16-T6)

This is the published 1.6.0 product matrix. It is the supported-OS and product-scope statement the
packaged `RELEASE-NOTES.txt` in every 1.6.0 asset points at; the 1.5.0 and earlier matrices later in
this file remain their own historical contracts and are unchanged. Meta Brain 1.6.0 was published as
`v1.6.0` on 2026-11-12 with byte copies of the reviewed candidate; identity, sizes and the public
smoke are in the [1.6.0 release record](release-1.6.0.md).

| Product | Version / asset | Entry and lifecycle |
| --- | --- | --- |
| CLI | `1.6.0`; public download `MetaBrain-CLI-1.6.0.exe`; candidate filename stays provenance-bound in the manifest | Dedicated Windows x64 setup EXE. Installs `cli/MetaBrain.Cli.exe`, the shared runtime under `service/`, the shared installer under `installer/` and `install-state.json`, and registers the `cli` component only. The owner CLI carries every cognitive workflow plus the workspace, typed-relation lifecycle/inspection, scoped hybrid search with relation candidates/ranked evidence and the optional document session. No Owner UI, SDK, repository or PowerShell glue is needed. |
| MCP Server | `1.6.0`; public download `MetaBrain-MCP-1.6.0.zip`; candidate filename stays provenance-bound in the manifest | Standalone self-contained ZIP with `mcp/MetaBrain.Mcp.exe`, the shared runtime under `service/`, `package-manifest.json`, the project `LICENSE`, `RELEASE-NOTES.txt`, `THIRD-PARTY-NOTICES.txt` and per-dependency license texts. Stdio transport; the argument list is exactly one of `--data-root <owner data root>` or `--config <service-settings.json>`. The agent surface is unchanged at 22 tools and adds no owner workspace-search or owner relation-acceptance authority; agent relation calls remain proposals. |
| Document surface | no separate product asset | The existing optional document preview/edit shell and loopback bridge remain compiled into the CLI/shared runtime. There is no relation or graph workbench, static site, separately installable UI or general web console. |
| Owner UI | none in 1.6 | No 1.6 setup, `owner-ui` component, build or download. The 1.1.0 WPF product, its published downloads, bytes and source remain unchanged history; 1.6 refuses to modify a 1.1 installation or share its live data root and endpoints. |

**Supported platform for these two 1.6.0 products:** 64-bit Windows releases that Microsoft lists as
supported for .NET 10 at release/publication time. The CLI and the MCP server need no desktop/WPF
capability, so Server Core/Nano Server is not excluded by a UI requirement. Linux, macOS and ARM are
out of scope. This is a framework-supported boundary, not a claim that every listed Windows SKU was
exercised. The self-contained assets need no installed .NET runtime, SDK, source checkout or
PowerShell. The owner-installed Microsoft Visual C++ v14 x64 Redistributable 14.43.34808 or later
remains a separate prerequisite for the dynamic native tokenizer, and neither asset bundles,
installs or downloads it. Both assets are unsigned: SHA-256 verifies the bytes and never
authenticates the publisher. Product-specific known limits are in the
[1.6.0 release record](release-1.6.0.md).

## Product and support matrix for 1.2.0 (S12-T6)

This is the current 1.2.0 product matrix. It is the supported-OS and product-scope statement that the
packaged `RELEASE-NOTES.txt` in every 1.2.0 asset points at; the 1.0.0/1.1.0 matrices later in this
file remain their own historical contracts and are unchanged.

| Product | Version / asset | Entry and lifecycle |
| --- | --- | --- |
| CLI | `1.2.0`; public download `MetaBrain-CLI-1.2.0.exe`; candidate filename stays provenance-bound in the manifest | Dedicated CLI setup EXE. Installs `cli/MetaBrain.Cli.exe`, the shared runtime under `service/`, the shared installer under `installer/` and `install-state.json`, and registers the `cli` component only. Needs no Owner UI, SDK, repository or PowerShell glue. |
| MCP Server | `1.2.0`; public download `MetaBrain-MCP-1.2.0.zip`; candidate filename stays provenance-bound in the manifest | Standalone self-contained ZIP with `mcp/MetaBrain.Mcp.exe`, the shared runtime under `service/`, `package-manifest.json`, the project `LICENSE`, `RELEASE-NOTES.txt`, `THIRD-PARTY-NOTICES.txt` and per-dependency license texts. Stdio transport; the argument list is exactly one of `--data-root <owner data root>` or `--config <service-settings.json>`. |
| Owner UI | none in 1.2 | No 1.2 setup, `owner-ui` component, build or download. The 1.1.0 WPF product, its published downloads, bytes and source remain unchanged history; 1.2 refuses to modify a 1.1 installation or share its live data root and endpoints. |

**Supported platform for these two 1.2.0 products:** 64-bit Windows releases that Microsoft lists as
supported for .NET 10 at release/publication time. The CLI and the MCP server need no desktop/WPF
capability, so Server Core/Nano Server is not excluded by a UI requirement. Linux, macOS and ARM are
out of scope. This is a framework-supported boundary, not a claim that every listed Windows SKU was
exercised. The self-contained assets need no installed .NET runtime, SDK, source checkout or
PowerShell. Both are unsigned: SHA-256 verifies the bytes and never authenticates the publisher.
Product-specific known limits are in the [1.2.0 release record](release-1.2.0.md).


## Product and support matrix for 1.5.0 (S15-T6)

The 1.5.0 release is published as `v1.5.0` on 2026-11-09. The product matrix below is the published
1.5.0 contract; the planned public names are now live download URLs. Candidate bytes, manifest and
checkpoint provenance remain unchanged (`fe9e585e` reviewed checkpoint; publication tag
`05ca71d1`). The published 1.0.0–1.4.0 releases remain available and byte-unchanged.

| Product | Version / asset (published download) | Scope |
| --- | --- | --- |
| CLI | 1.5.0; planned public download `MetaBrain-CLI-1.5.0.exe`; candidate filename stays provenance-bound in the manifest | Dedicated Windows x64 setup for the owner CLI and shared runtime, self-contained for .NET. The dynamic tokenizer requires a separate owner-installed Microsoft Visual C++ v14 x64 Redistributable version 14.43.34808 or later. Setup checks it read-only and refuses before extraction/install when unavailable; the owner installs it directly from Microsoft. No model weights are bundled. Hybrid search additionally requires an owner-selected local model directory with the pinned E5 revision files. |
| MCP Server | 1.5.0; planned public download `MetaBrain-MCP-1.5.0.zip`; candidate filename stays provenance-bound in the manifest | Standalone MCP server ZIP and shared runtime, self-contained for .NET; requires the same owner-installed x64 v14 runtime. MCP startup checks it read-only and refuses before creating a data root when unavailable. The ZIP does not bundle, download, or install the runtime. The 22-tool scoped agent surface is unchanged and does not expose owner workspace search. |
| Document surface | No separate product asset | The existing optional document preview/edit surface remains part of the CLI/shared runtime; this task does not change its behavior. |
| Owner UI | None | The 1.1.0 WPF Owner UI remains frozen; no 1.5.0 WPF build, installer or download is planned. |

The intended support boundary remains 64-bit Windows releases supported for .NET 10 at publication time; the Microsoft v14 x64 prerequisite documentation lists Windows 10/11 and Server 2016/2019/2022/2025, but product-tested SKU coverage is not asserted. The source-built tokenizer DLL/archive/generated graph stay in ignored repository-local staging; the versioned Cargo lock, text provenance and complete notice source are identity-pinned. Candidate assembly, member/hash verification, packaged MCP consumer proof and the isolated 1.4→1.5 upgrade/data-preservation proof were recorded in the reviewed S15-T6 evidence; that review PASS, the exact-snapshot checkpoint and the final differential are sprint gates, not publication authority or a legal conclusion about third-party terms. The external v14 runtime remains an owner-installed prerequisite and is not part of either asset.

## Product and support matrix for 1.4.0 (S14-T6)

This is the current published 1.4.0 product matrix. It is the supported-OS and product-scope statement that the
packaged `RELEASE-NOTES.txt` in every 1.4.0 asset points at; the 1.3.0, 1.2.0, 1.1.0 and 1.0.0
matrices remain their own historical contracts and are unchanged.

| Product | Version / asset | Entry and lifecycle |
| --- | --- | --- |
| CLI | `1.4.0`; public download `MetaBrain-CLI-1.4.0.exe`; candidate filename stays provenance-bound in the manifest | Dedicated CLI setup EXE. Installs `cli/MetaBrain.Cli.exe`, the shared runtime under `service/`, the shared installer under `installer/` and `install-state.json`, and registers the `cli` component only. The owner CLI carries every cognitive workflow: the six-facet taxonomy, encrypted revisioned passage annotations, annotation query/review, and lifecycle/intention/recall for both memory items and classified annotations. The workspace, search and optional `open` document surfaces are unchanged. Needs no Owner UI, SDK, repository or PowerShell glue. |
| MCP Server | `1.4.0`; public download `MetaBrain-MCP-1.4.0.zip`; candidate filename stays provenance-bound in the manifest | Standalone self-contained ZIP with `mcp/MetaBrain.Mcp.exe`, the shared runtime under `service/`, `package-manifest.json`, the project `LICENSE`, `RELEASE-NOTES.txt`, `THIRD-PARTY-NOTICES.txt` and per-dependency license texts. Stdio transport; the argument list is exactly one of `--data-root <owner data root>` or `--config <service-settings.json>`. The agent tool surface is unchanged from 1.3.0: no cognitive annotation, taxonomy, lifecycle, intention or recall operation is exposed to agents. |
| Document surface | none as a separate asset | The document HTML/CSS/JS shell and the loopback bridge are compiled into the CLI/shared runtime; they are not a static site, a separately installable UI or a general web console, and the CLI cognitive/search/read/revise/restart/unlock path never needs them. Only the optional `open` preview/edit session launches a browser, and it carries no annotation review controls. |
| Owner UI | none in 1.4 | No 1.4 setup, `owner-ui` component, build or download. The 1.1.0 WPF product, its published downloads, bytes and source remain unchanged history; this release refuses to modify a 1.1 installation or share its live data root and endpoints. |

**Supported platform for these two 1.4.0 products:** 64-bit Windows releases that Microsoft lists as
supported for .NET 10 at release/publication time. The CLI and the MCP server need no desktop/WPF
capability, so Server Core/Nano Server is not excluded by a UI requirement. Linux, macOS and ARM are
out of scope. This is a framework-supported boundary, not a claim that every listed Windows SKU was
exercised. The self-contained assets need no installed .NET runtime, SDK, source checkout or
PowerShell. The optional `open` document session additionally needs an installed Chromium-based
browser (Chrome or Edge) on the same machine; it fails closed when no browser is available and writes
no plaintext HTML, draft or temp file. Both assets are unsigned: SHA-256 verifies the bytes and never
authenticates the publisher. Product-specific known limits are in the [1.4.0 release record](release-1.4.0.md).

## Product and support matrix for 1.3.0 (S13-T6)

This is the current 1.3.0 product matrix. It is the supported-OS and product-scope statement that the
packaged `RELEASE-NOTES.txt` in every 1.3.0 asset points at; the 1.2.0, 1.1.0 and 1.0.0 matrices later
in this file remain their own historical contracts and are unchanged.

| Product | Version / asset | Entry and lifecycle |
| --- | --- | --- |
| CLI | `1.3.0`; public download `MetaBrain-CLI-1.3.0.exe`; candidate filename stays provenance-bound in the manifest | Dedicated CLI setup EXE. Installs `cli/MetaBrain.Cli.exe`, the shared runtime under `service/`, the shared installer under `installer/` and `install-state.json`, and registers the `cli` component only. The workspace search and the optional foreground `open` document session are part of this CLI and its shared runtime. Needs no Owner UI, SDK, repository or PowerShell glue. |
| MCP Server | `1.3.0`; public download `MetaBrain-MCP-1.3.0.zip`; candidate filename stays provenance-bound in the manifest | Standalone self-contained ZIP with `mcp/MetaBrain.Mcp.exe`, the shared runtime under `service/`, `package-manifest.json`, the project `LICENSE`, `RELEASE-NOTES.txt`, `THIRD-PARTY-NOTICES.txt` and per-dependency license texts. Stdio transport; the argument list is exactly one of `--data-root <owner data root>` or `--config <service-settings.json>`. The agent tool surface is unchanged; the document bridge is not an agent tool. |
| Document surface | none as a separate asset | The document HTML/CSS/JS shell and the loopback bridge are compiled into the CLI/shared runtime; they are not a static site, a separately installable UI or a general web console, and the CLI search/read/revise/restart/unlock path never needs them. Only the optional `open` preview/edit session launches a browser. |
| Owner UI | none in 1.3 | No 1.3 setup, `owner-ui` component, build or download. The 1.1.0 WPF product, its published downloads, bytes and source remain unchanged history; this release refuses to modify a 1.1 installation or share its live data root and endpoints. |

**Supported platform for these two 1.3.0 products:** 64-bit Windows releases that Microsoft lists as
supported for .NET 10 at release/publication time. The CLI and the MCP server need no desktop/WPF
capability, so Server Core/Nano Server is not excluded by a UI requirement. Linux, macOS and ARM are
out of scope. This is a framework-supported boundary, not a claim that every listed Windows SKU was
exercised. The self-contained assets need no installed .NET runtime, SDK, source checkout or
PowerShell. The optional `open` document session additionally needs an installed Chromium-based
browser (Chrome or Edge) on the same machine; it fails closed when no browser is available and writes
no plaintext HTML, draft or temp file. Both assets are unsigned: SHA-256 verifies the bytes and never
authenticates the publisher. Product-specific known limits are in the [1.3.0 release record](release-1.3.0.md).

## Freeze identity and immutability

- Candidate identity is immutable provenance: candidate directories, `candidate-manifest.json`, and
  internal asset filenames bind the reviewed source, candidate ID, product version, file sizes and
  SHA-256. Public names are a separate output mapping and must not rewrite the manifest or internal
  candidate files.
- Public 1.0.0 download names are exactly `MetaBrain-CLI-1.0.0.exe`,
  `MetaBrain-UI-1.0.0.exe`, and `MetaBrain-MCP-1.0.0.zip`. Future release publication must use the
  same simple `MetaBrain-<product>-<version>.<ext>` mapping (UI uses `UI`); verify collision-free
  destination names before renaming existing assets, preserve bytes/tag, and stop on collision.
  Do not upload aliases or duplicates.
- The manifest/record includes source revision, candidate ID, product versions, exact asset layout, file sizes and SHA-256, dependency/license notices and redistribution findings, supported OS and known limits, release notes, compatibility and truthful signing status. SHA-256 verifies bytes, not publisher identity. Do not publish private worker/review/checkpoint evidence, vault data, source snapshots, credentials, tokens, host-specific paths or generated build/private records.

## Product and distribution matrix

| Product | Version / asset | Entry and lifecycle |
| --- | --- | --- |
| CLI | `1.0.0`; public download `MetaBrain-CLI-1.0.0.exe`; candidate filename remains provenance-bound in the manifest | Dedicated CLI installer; end user does not need Owner UI, SDK, repository or PowerShell glue. Installed `cli/MetaBrain.Cli.exe` remains the CLI entrypoint. |
| Owner UI | `1.0.0`; public download `MetaBrain-UI-1.0.0.exe`; candidate filename remains provenance-bound in the manifest | Separate genuinely graphical installer, not command-line setup with internal flags. UI setup allows the owner to select install and data locations and launch the UI. `owner-ui/MetaBrain.OwnerUi.exe` remains the application entrypoint. |
| MCP Server | `1.0.0`; public download `MetaBrain-MCP-1.0.0.zip`; candidate filename remains provenance-bound in the manifest | Standalone self-contained ZIP with `mcp/MetaBrain.Mcp.exe`, shared runtime under `service/`, `package-manifest.json`, notices and per-dependency license texts. The manifest records exact entrypoint, stdio transport, exclusive argument choices, help/version commands, provenance, file hashes, client compatibility evidence and known limits. |
| Website/guides | Static public landing page for exact candidate assets | Download links for all three products; CLI/UI quick starts, scenario guides, normal Codex CLI/OMP connection, security, FAQ and troubleshooting. Responsive rendering and every download link must resolve to the exact reviewed release. No product-flow walkthrough is required or permitted as a substitute for inherited Sprint 9 evidence. |
| Release record | Candidate manifest/release notes | Trace every download to exact candidate, provenance, dependencies/licenses, OS/limits, compatibility and signing disclosures. Public site/release content is sanitized. |

### Reuse and shared runtime

The S9 implementation is `scripts/release/publish-release-bundle.ps1`, one self-contained `win-x64` payload/zip with all five directories and a file manifest; `src/MetaBrain.Installer/Program.cs` is a command-line per-user installer, and `InstallCommand.cs`/`InstallLayout.cs` implement the shared payload and separate install/data roots. This is accepted S9 packaging evidence, not by itself evidence for standalone installers. S10-T3 adds the separate candidate-bound CLI setup EXE and component-aware shared installation state; S10-T4 adds a distinct WPF graphical Owner UI setup EXE over the same shared installer lifecycle.

**Chosen shared-runtime ownership/version contract:** the CLI and UI installers are two entry-specific front doors to one per-user Meta Brain installation identity and one authoritative shared runtime. They may install/update their own frontend files and register their installed component against that identity; they do not own duplicate host or data copies. All entrypoints resolve the same selected data root/settings/endpoints and the one shared locked host. A runtime update is atomic at that shared installation identity and is accepted only when the complete release set (CLI/UI/MCP/runtime/installer) matches one candidate manifest/version. If a different frontend/runtime version is already active or registered, refuse the conflicting update with a clear remediation rather than silently choosing whichever installer ran last. Do not replace runtime files while its process is live; use the existing drain/lock lifecycle and fail honestly if it cannot complete. Removing one frontend leaves the shared runtime while another registered frontend/MCP package depends on it. Removing the final installed frontend may remove app/runtime files only, never the data root. MCP can run from its self-contained package and select the same explicit instance without requiring either owner frontend to be open.

The shared installer state now records the registered frontend components and candidate identity. T3 installs/removes only the CLI frontend, while the dedicated graphical Owner UI setup uses the same state, candidate identity, shared runtime and recorded data root. Both frontends preserve the shared runtime while another registered component remains, keep the data root, stage app-directory replacement before swapping, refuse conflicting shared candidates/version, and refuse replacement when the host cannot drain cleanly. The Owner UI setup is a separate self-contained Windows x64 EXE with a real location-selection/install/update/remove window; it is not the Owner UI payload archive and does not bootstrap through CLI or PowerShell. It does not create a second instance, settings format, data root, policy, store or host registration.

The MCP archive is independently extracted to a stable directory; client `command` is the
absolute path to its extracted `mcp/MetaBrain.Mcp.exe`, with exactly one `args` pair:
`["--data-root", "<owner-data-root>"]` or `["--config", "<service-settings.json>"]`.
The sibling `service/MetaBrain.Connections.exe` is part of the self-contained package and is
resolved automatically. Accepted Sprint 9 T7 evidence observed Codex CLI 0.164.0 and Oh My Pi
18.12.6; these are evidence points, not a minimum/maximum compatibility range.

## Fresh, existing and removal cases

| Case | Required behavior |
| --- | --- |
| Fresh roots | Install root has app/runtime files and install state; data root is distinct and non-overlapping (documented sibling convention). Install creates no vault and does not unlock, provision, autostart or start unless explicitly requested. Startup is locked. No global PATH/profile, ACL, service registration, firewall or permission changes. |
| Existing root, either installation order | CLI then UI, UI then CLI, or MCP with either owner frontend selects the same existing root, service settings, endpoint names, host and authoritative state; it must not overwrite settings or create a second instance/writer. Closing an entrypoint does not stop a host used by another. |
| Upgrade | Use one complete source/candidate release. Drain/stop the shared host before changing binaries; if it is live or drain fails, refuse with remediation, not success. Replace app files atomically as feasible, retain selected data root, settings and endpoints, and never overwrite vault/key, original sources, snapshots, backups or recovery material. No implicit schema migration beyond existing explicit owner contract. |
| Uninstall one frontend | Remove only that frontend's files/registration. Keep shared runtime while any other frontend or installed MCP integration needs it; do not break it or force it to another version. Preserve every data-root byte. |
| Uninstall final frontend / reinstall | Remove application/runtime only; data root remains untouched. Reinstall/reselect opens the same data using the owner's key. Restart always starts locked; no sessions/tokens revive. |

The current one-payload installer establishes current install/data root separation, in-place application upgrade and data-preserving uninstall (`docs/OPERATIONS.md:10-23,52-110`; `src/MetaBrain.Installer/InstallCommand.cs`; S9-T6 evidence). The separate-frontend component ownership cases above are the required extension, not historical proof. No S10 product behavior or lifecycle verification is asserted here.

## Platform and runtime

- Product architecture is Windows x64, self-contained; Linux/macOS/ARM are out of scope. `net10.0-windows`, Windows named pipes, DPAPI and WPF establish Windows-only APIs, not a complete product-tested OS matrix. `.NET 10` is LTS through November 2028 (Microsoft Learn: [releases and support](https://learn.microsoft.com/en-us/dotnet/core/releases-and-support)). Microsoft's [.NET 10 supported OS matrix](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md) lists Windows x64 support for Windows 11 23H2 Enterprise, 24H2, 25H2 and 26H1; Windows 10 21H2 Enterprise/IoT, 1809 Enterprise LTSC/IoT, and 1607 Enterprise LTSC; and Windows Server 2012/R2 (active ESU required), 2016, 2019, 2022, 2025 and Server 23H2. Server Core is listed separately; do not imply the WPF Owner UI is supported there. OS publisher lifecycle and .NET support can change; re-check the official source at actual release.
- **Product support statement for this candidate:** claim compatibility only for 64-bit Windows client/server OS releases that Microsoft lists as supported for .NET 10 at release time and that satisfy the product's required desktop/WPF capabilities; exclude unsupported Windows 10 editions/builds, Server Core/Nano for the UI, Linux/macOS and ARM. This is a framework-supported candidate boundary, not an assertion that every listed Windows SKU was exercised. S9 evidence documents real Windows x64 package/entrypoint/lifecycle tests but does not name a complete OS matrix. The final release record must retain this distinction and state any product-specific verified OS build(s) actually measured in T2–T7.
- End users need no SDK, repository, installed .NET runtime or PowerShell for self-contained assets. The single-file CLI and Owner UI setup hosts may use the .NET host's per-user temporary bundle-extraction cache under `%TEMP%\.net` at launch; they do not edit PATH, profiles or environment settings. Build requires the existing .NET 10 SDK/release script; the current script itself uses PowerShell. Codex CLI/OMP are optional consumers of the stdio MCP server, not app runtime prerequisites.

## Repository-local website and owner-controlled hosting

**Chosen website format/tooling:** static HTML/CSS under `website/`; no JavaScript application framework, frontend package manager or third-party site dependency. `powershell.exe -NoProfile -File scripts/site/build.ps1` validates the accepted candidate's provenance, all three asset sizes and SHA-256 hashes, and emits sanitized site content plus byte-identical local candidate copies named with the public download contract into ignored `dist/site/`. Publication mode links to those short names at the GitHub Release URL and reflects published status; it is only deployed after the owner-authorized in-place asset rename. The default local preview remains honest and links only to local copies; preview server is `python -m http.server --bind 127.0.0.1 --directory dist/site 8000`. Candidate identity and checksums are rendered from its manifest. References to internal worker/review/checkpoint records are omitted from the served runbook copy. The public release record is `docs/release-1.0.0.md`. Local output is not a public deployment.

**Owner-selected hosting:** the actual public repository is `https://github.com/triet4p/my-meta-brain`. GitHub Release `v1.0.0` and GitHub Pages at `https://triet4p.github.io/my-meta-brain/` are published; records P1/P2 document their current state. The Release's existing long-name assets must be renamed in place, without duplicate upload, after the authorized evidence review/checkpoint gates. Target-name collisions stop the operation. Deploy the updated published-status site only after the rename; no repository workflow or source/site publication is performed by this implementation worker.

## Signing and third-party redistribution

- **Owner decision, 2026-10-26:** release 1.0.0 is **unsigned**; no certificate is required for this release. State this prominently and truthfully; SHA-256 is an integrity check only and not publisher identity. Never claim a signature, guide users to disable SmartScreen/Defender or weaken a security policy, or manufacture a publisher identity. No certificate is currently established/needed for the chosen unsigned 1.0.0 contract.
- Existing first-party product `.csproj` files inspected (CLI, Owner UI, MCP, Installer) have project references to repository Connections and no direct external `PackageReference`; the self-contained .NET runtime and dependency notices remain governed by their included terms. The release assembler inventories dependency license texts separately from the project MIT license. Project license: the owner selected MIT for Meta Brain, preserving the repository-owner attribution as `Copyright (c) 2026 triet4p`. Root `LICENSE` applies to project source and is included separately in each distributed product package; it does not replace or relicense third-party notices or dependency terms. This is not a complete transitive publish inventory; applicable dependency terms remain separate.

## Evidence and ownership boundaries

This contract is derived from the current sprint plan, S9-T6 source/runbook/evidence, project files, `.gitignore`, Microsoft .NET support sources and owner decisions received 2026-10-26. It is not a product test, installer/site implementation, support guarantee beyond the explicit boundary above, release approval, publication authorization, or evidence review PASS. Main owns sprint plans and status. Worker-owned task evidence is `artifacts/sprint-10/task-1.md` (ignored). No changelog entry is appropriate for this documentation-only planning contract. Do not overwrite historical release assets or prior evidence.
