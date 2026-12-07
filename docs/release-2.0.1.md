# Meta Brain 2.0.1 — exact local candidate and release-delta record

> **Publication:** `v2.0.1` on GitHub Releases with exactly two renamed public assets — [MetaBrain-CLI-2.0.1.exe](https://github.com/triet4p/my-meta-brain/releases/download/v2.0.1/MetaBrain-CLI-2.0.1.exe) and [MetaBrain-MCP-2.0.1.zip](https://github.com/triet4p/my-meta-brain/releases/download/v2.0.1/MetaBrain-MCP-2.0.1.zip) — byte copies of the frozen candidate below (name mapping only, per the [release contract](release-contract.md#freeze-identity-and-immutability)).

**Status: exact local 2.0.1 candidate assembled and verified from reviewed source; owner-authorized direct publication (no sprint gate cycle for this patch).** Normative sources: [roadmap §7/§8](ROADMAP-2.0.md), [release contract](release-contract.md), [CR03](REQUIREMENTS.md#approved-change-record--cr03-2026-11-01).

## Candidate identity

| Field | Value |
|---|---|
| Product / version / RID | Meta Brain `2.0.1`, `win-x64`, self-contained |
| Source HEAD | `f98a6354d5c50eaaed405a6ac08e656b3` (version bump + `skills install`, committed and pushed) |
| Candidate directory | `runtime/release-candidates/2.0.1-win-x64-f98a6354d5c5-tree5daa17e8a5af-41a122570308` (ignored) |
| Candidate ID / source identity | `41a122570308` / `f98a6354d5c5-tree5daa17e8a5af` |
| Assembly-instant tree digest | `5daa17e8a5af5b542803927765f333c2606fa803e1e840fde1ead7cc379c897c` |
| Assembler | `scripts/release/assemble-candidate.ps1`, unchanged; one invocation, offline restores, four Release publishes, `VERIFIED` / `CANDIDATE` |
| Signing | unsigned; SHA-256 detects byte changes but does not authenticate the publisher |
| Assets | exactly two: the dedicated CLI setup and the standalone MCP ZIP; no WPF/UI installer |

`source.workingTreeIncluded=true`: the digest covers the tracked/non-ignored population enumerated by `git ls-files --cached --others --exclude-standard` minus the assembler's documented exclusions. It includes two pre-existing untracked learn notes (`docs/learn/README.md`, `docs/learn/stage-2-notes.md`) that are stable and not part of any asset. Documentation written after assembly (this record, release notes, contract entry) is not compiled into either asset.

## Exact assets

| Product | Candidate filename | Bytes | SHA-256 |
|---|---|---|---|
| CLI setup | `MetaBrain-CLI-2.0.1-win-x64-f98a6354d5c5-tree5daa17e8a5af-41a122570308.exe` | 234,683,610 | `c3983f740e50e920926054292ed2335c59f552b3dd4222cae960ee24521ba66b` |
| MCP package | `MetaBrain-MCP-2.0.1-win-x64-f98a6354d5c5-tree5daa17e8a5af-41a122570308.zip` | 90,194,901 | `45bc795c445e32aa7fb6a341019f89a4b2f439212bb89033387f5a2003c6debb` |
| Candidate manifest | `candidate-manifest.json` | (in candidate dir) | (verified by assembler) |

- Embedded CLI setup payload: **135,298,827 bytes / SHA-256 `e4abed835c510082c3e0f7a32a8f121df6f07aaf6058a8eaee5c63d70425c136`**.
- MCP ZIP members include `mcp/MetaBrain.Mcp.exe` and `service/MetaBrain.Connections.exe`, `package-manifest.json`, project `LICENSE`, `RELEASE-NOTES.txt`, `THIRD-PARTY-NOTICES.txt` and per-dependency license texts; 26 scoped agent tools, no owner workspace search.
- No historical asset was retagged, relabelled or substituted; both assets were built from the reviewed 2.0.1 source. Public downloads use the simple mapped names.
| `licenses.nuget.org-MIT.html` | 2,442 | `0ff20ddac3d7ee3c94cd6b60bef6537b4c4f6815063ab28228ab8ca563b1fe8e` | `https://licenses.nuget.org/MIT`, hash-matched |
| `spdx-MIT.html` | 13,452 | `b7eaaa2c58e7b36f76e1562cb4070a1e15ad52ee0a7386c724039bb929d3d078` | `https://spdx.org/licenses/MIT.html`, hash-matched |
| `THIRD-PARTY-NOTICES.TXT` (package) | 78,041 | `6d15e10a101c6bfff2ab4429ed061bf76c456fc4b23ad6b03e0d0f8377148a21` | nupkg member, hash-matched |
| `Cargo.lock` / native notices | tracked | `7597e8861f7368d02ea5daded9b71cbc226286ffbf1bbe7ad57f3d719b53d48f` / `1d67c3d687bc74fcd4226ce4288896938a903542c16b02faaf8ae866d1f6f94e` | repository |

| Input | Bytes | SHA-256 | Restored from |
|---|---|---|---|
| `hf_tokenizers.dll` (x86_64-pc-windows-msvc) | 3,198,464 | `4595800ae02f9c7c96d583347e6cf1e2ddd17c26348ac8169c831dca28b7480d` | 1.7.0 fixture copy, hash-matched |
| `tokenizers-dotnet-b8eaa77d-source.zip` | 1,236,124 | `2ee9c2d81aba55396ca67544765bd5cf2438ff35b5a959fe820915e449f77ded` | GitHub codeload archive for commit `b8eaa77d`, hash-matched |
| `dotnet-vmr-LICENSE.TXT` | 1,115 | `ae48df11a335dc1a615f4f938b69cba73bcf4485c4f97af49b38efb0f216353b` | 1.7.0 MCP ZIP (`dist/`) member, hash-matched |
| `System.Numerics.Tensors-10.0.14-COPYRIGHT.txt` | 46 | `30bedab2f6c25a864a0c7ceac40f5c4ce1816684db188e87644e72acf6a2b8c3` | 1.7.0 MCP ZIP (`dist/`) member, hash-matched |
| `dotnet-vmr-THIRD-PARTY-NOTICES.txt` | 265,586 | `5a90be9000b5c2f928dead74be4e86952420d1160fa38f6f2d34526eeee49ff6` | `raw.githubusercontent.com/dotnet/dotnet@0427b9ab`, hash-matched |
| `System.Numerics.Tensors-README.md` | 122 | `2ab3b3eb4a6e7e398c631d7187a3f9b99560405387dd0cee9013dc1f202b935e` | same commit `src/runtime/src/libraries/System.Numerics.Tensors/README.md`, hash-matched (per S18-T6 procedure) |
| `licenses.nuget.org-MIT.html` | 2,442 | `0ff20ddac3d7ee3c94cd6b60bef6537baf7058b7fcd71228033c5e6685a9` no — `0ff20ddac3d7ee3c94cd6b60bef6537b4c4f6815063ab28228ab8ca563b1fe8e` | `https://licenses.nuget.org/MIT`, hash-matched |
| `spdx-MIT.html` | 13,452 | `b7eaaa2c58e7b36f76e1562cb4070a1e15ad52ee0a7386c724039bb929d3d078` | `https://spdx.org/licenses/MIT.html`, hash-matched |
| `THIRD-PARTY-NOTICES.TXT` (package) | 78,041 | `6d15e10a101c6bfff2ab4429ed061bf76c456fcb4429ed061bf76c456fcb` no — `6d15e10a101c6bfff2ab4429ed061bf76c456fcb4429ed061bf76c456fcb` | nupkg member, hash-matched |
| `Cargo.lock` / native notices | tracked | `7597e8861f7368d02ea5daded9b51cbc226286ffbf1bbe7ad57f3d719b53d48f` / `1d67c3d687bc74fc…` | repository |
| Offline NuGet feed | — | pinned versions | global cache copies + registry 10.0.15 runtime packs (`aspnetcore`/`netcore`/`windowsdesktop`) |

The offline feed holds the same registry bytes the projects pin; the build itself made no network call. `Cargo.lock` package count (86/85) and the Visual C++ v14 x64 `14.43.34808` prerequisite metadata are unchanged from 2.0.0.

## Verification actually observed

All runs used the exact candidate bytes or binaries installed/extracted from them under ignored repository-local roots. No owner vault, real PATH/registry/profile/service/ACL, provider or network beyond the documented public downloads; no historical asset touched.

- **Assembly and integrity.** One unchanged assembler run: offline restores, four Release publishes, `VERIFIED` / `CANDIDATE`. Guarded `-VerifyOnly` re-run against the same directory → `VERIFIED`. Asset sizes and SHA-256 independently recomputed and equal the manifest.
- **CLI setup.** `--version` → `MetaBrain CLI Setup 2.0.1`; `--verify-payload` → 135,298,827 bytes / `e4abed83…`, exit 0.
- **Installed CLI component.** Fresh sibling roots, CLI-only install (no PATH opt-in): `metabrain --version` → `metabrain 2.0.1`, byte-identical to `MetaBrain.Cli.exe`; install state recorded product `2.0.1`; vault `uninitialized`, first start locked.
- **Packaged feature.** The installed `metabrain` ran `lifecycle start` (locked) and `lifecycle connect`/`owner status` (reachable, `vault=uninitialized`); `owner skills install` fetched `metabrain-recall` from the public repo byte-identical with the committed skill, exit 0.
- **Packaged MCP.** Extracted ZIP: `mcp/MetaBrain.Mcp.exe --version` → `MetaBrain.Mcp 2.0.1`; stdio `initialize` (`2025-11-25`) → `serverInfo {name: "metabrain-agent", version: "2.0.1"}`; `tools/list` → the unchanged 26 tools.
- Service stopped after the smoke; no MetaBrain process remains.

Not executed or not claimed here: independent evidence review, Bronze exact-snapshot checkpoint, end-of-sprint differential (waived by owner for this patch; publication is the owner's direct authorization); installed-host upgrade, browser/WPF replay, semantic/index work, provider/model runs, benchmark or compatibility-range claims. The 2.0.0 evidence for unchanged surfaces is inherited, not re-derived.

## Source binding and delta

The candidate binds HEAD `f98a6354d5c…` and tree digest `5daa17e8a5af…`. The only compile-affecting delta from 2.0.0 is `Directory.Build.props` (2.0.0 → 2.0.1) plus the reviewed `owner skills install` command group, its help text, changelog entry and the five skill packs with their docs. No vault, workspace, crypto/key, envelope, protocol or dependency change.

See the [release notes](release-notes-2.0.1.md), the [contract matrix](release-contract.md) and the [2.0.0 record](release-2.0.0.md) for the inherited baseline.
