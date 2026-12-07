# Meta Brain — Codebase Learning Map

Bản đồ học codebase **Meta Brain (v2.0.0)** theo phương pháp vertical-slice (từ lõi deterministic ra các tích hợp ngoại vi), kết hợp đối chiếu **nghiệp vụ + Design Patterns + cầu nối C# cho người rành OOP/Java/Python**.

## 1. Foundational Maps (Phase 1)

- [UML Use Case Diagram](use-case-diagram.html) — Các Actor (`Owner`, `AI Agent`, `Background Loops`), 4 Subsystem và invariant cốt lõi.
- [UML Component &amp; Runtime Architecture](architecture-diagram.html) — Process thật (`MetaBrain.Cli`, `MetaBrain.Mcp`, `MetaBrain.Connections`, `DocumentBridgeServer`), datastore, và cảnh báo vùng legacy (`MetaBrain.OwnerUi`).
- [Trust &amp; Data Boundary](trust-boundary-diagram.html) — Cách tách `ControlPipe` vs `AgentPipe`, xác thực Windows SID, vòng đời key theo `UnlockEpoch` và DPAPI handoff.
- [Core Sequence Diagram](core-sequence-diagram.html) — Luồng gọi end-to-end từ CLI/MCP qua Named Pipe, Application gate, Core, và Encrypted Store (Stage 1).
- [Stage-2 Sequence Diagram](stage-2-sequence-diagram.html) — Luồng tri thức end-to-end: Owner write (OCC) → Agent proposal → Owner review → Lifecycle + Recall → Relations (Stage 2).

## 2. Reading Principles

1. **Bỏ qua bẫy legacy:** Không đọc `src/MetaBrain.OwnerUi` và `src/MetaBrain.OwnerUi.Setup` (đóng băng từ bản 1.1.0 theo CR03/D089).
2. **Đọc theo lát cắt dọc (Vertical Slice):** Mỗi luồng đi từ *Entrypoint (CLI/MCP/HTTP) → Boundary (`NamedPipeService` / `ServiceRequestHandler`) → Domain (`MetaBrain.Core`) → Persistence (`EncryptedVaultStore` / Index)*.
3. **Why trước, Cú pháp sau:** Nắm bài toán bảo mật/epistemic trước khi giải thích idiom C# (`record`, `Span<byte>`, `using`, `CancellationToken`, `CryptographicOperations.ZeroMemory`).

## 3. Stage Roadmap (Phase 2)

| Stage | Phạm vi &amp; Luồng chính | Câu hỏi trọng tâm &amp; Pattern cần nắm | Detailed Notes | Status |
|---|---|---|---|---|
| **Stage 1 (Done)** | **Vault Lifecycle, IPC &amp; Scoped Auth:** Provision/Unlock/Lock, `NamedPipeService`, `ServiceRequestHandler`, Catalog → Request → Preview → DPAPI Handoff → Redeem → `ScopedRead` | Vì sao phải có `UnlockEpoch` và `Authorize-Decrypt-Reauthorize`? Pattern Command Dispatcher, Capability Token, Single-Use Redemption, Zero-Memory trong C#. | [stage-1-notes.md](stage-1-notes.md) | `[x]` Done |
| **Stage 2 (Done)** | **Epistemic Core & Relations:** `MemoryItemService`, `ProposalService` & `ProposalReviewService`, `LifecycleService` & `RecallPolicyService`, `RelationService` | Làm sao tách biệt `author` vs `executor` vs `evidence`? Optimistic Concurrency qua `revision`, Idempotency Key, kiểm tra chu trình DAG (`derived_from` / `supersedes`). | [stage-2-notes.md](stage-2-notes.md) + [stage-2-sequence-diagram.html](stage-2-sequence-diagram.html) | `[x]` Done |
| **Stage 3 (Done)** | **Ingestion, Workspace & DocumentBridge:** `SourceIngestionCoordinator`, `CodexSessionNormalizer` / `OmpSessionNormalizer`, `ResearchCaptureService`, `EncryptedWorkspaceStore`, `CognitiveAnnotationService`, `DocumentBridgeServer` | Fail-closed vs encrypted raw preservation (CR02), chống reparse/symlink traversal, viết HTTP/1.1 responder tối giản an toàn không cần web framework. | [stage-3-notes.md](stage-3-notes.md) | `[x]` Done |
| **Stage 4 (Done)** | **Encrypted Search & Hybrid Recall:** `EncryptedPrivateIndexStore`, `WorkspaceHybridSearchService`, `PinnedE5WorkspacePassageEmbeddingModel`, `WorkspaceContextPackService` | Vì sao index là rebuildable AEAD derivative? Kỹ thuật bounded memory directory + disk spill, AAD binding offset, 2-hop `rankedEvidence` chống score gaming. | [stage-4-notes.md](stage-4-notes.md) | `[x]` Done |
| **Stage 5 (Done)** | **Host Supervision, Background Loops & Maintenance:** `InstanceLifecycle`, `BackgroundRefreshGate` & 4 background workers, `VaultBackupService`, `PurgeService`, `VaultSchemaUpgradeEngine`, lướt qua `MetaBrain.Installer` | Chống tái sử dụng PID bằng `StartedUtcTicks`, atomic pointer swap + rollback, schema upgrade không mất dữ liệu, và layout đóng gói release. | [stage-5-notes.md](stage-5-notes.md) | `[x]` Done |
