# Stage 1 — Backbone: Vault Lifecycle, IPC & Scoped Agent Auth

> **Mục tiêu Stage 1:** Hiểu tường tận trục xương sống của Meta Brain — vòng đời trạng thái của Vault, vì sao dùng Shared Host + 2 Named Pipe tách biệt, bản đồ đầy đủ các loại key/token lưu ở đâu và tại sao, cùng quy trình Auth + ma trận quyền giữa Owner và Agent.

Sơ đồ tương tác: [Core Sequence Diagram](core-sequence-diagram.html)

---

## 0. Tổng quan Thiết kế & Vòng đời Vault

### 0.1. Vòng đời 5 trạng thái của Vault (`VaultLifecycle.State`)
Trong `VaultLifecycle.cs#L52-L71`, Vault vận hành như một máy trạng thái chặt chẽ gồm **5 trạng thái**:

1. **`uninitialized`:** Chưa có thư mục `vault/` và `vault-header.json`. Chỉ chấp nhận `vault.provision`.
2. **`locked` (Mặc định khi khởi động):** Service luôn bật lên ở trạng thái này (`InstanceLifecycle.cs#L18-L21`). RAM không giữ key → mọi thao tác đọc/ghi dữ liệu private bị từ chối với `"vault_locked"` (chỉ cho phép lệnh công khai như đọc `published-catalog.json` hoặc `owner.status`).
3. **`unlocked`:** Sau khi Owner gọi `vault.unlock` (passphrase) hoặc `vault.recover` (recovery code):
   - Giải mã `manifest.enc` và gọi `_store.ReconcileUnpublished(manifest)` để dọn rác/file staged do crash trước đó (`VaultLifecycle.cs#L124`).
   - Tăng bền vững **`UnlockEpoch` (+1)** vào `scope-grants.enc` (`BumpUnlockEpochLocked`, `VaultLifecycle.cs#L1841-L1871`), khiến mọi token/grant/session từ lần mở trước tự động thành `Superseded`.
   - Dẫn xuất `IndexKey` từ `DataKey` qua HKDF-SHA256.
4. **`locking` (Trạng thái drain chuyển tiếp):** Khi Owner gọi `vault.lock`:
   - Bật `_locking = true` để chặn ngay mọi operation mới (`TryBeginOperation()` trả về `null`).
   - Hủy `_lockCancellation` (ngắt batch read) và `_refreshCancellation` (dừng background refresh).
   - Chờ toàn bộ request đang dở (`_activeOperations`) rút hết về `0` qua `TaskCompletionSource`, rồi gọi `ClearUnlockedState()` để `ZeroMemory` key, xóa toàn bộ session agent (`ClearSessions`) + index cache, tăng `_lockEpoch++` và chuyển về `locked`.
5. **`upgrading` (Maintenance Lease):** Khi Vault đang `locked` và không có thao tác nào chạy, `TryBeginMaintenance()` (`VaultLifecycle.cs#L202-L214`) cấp quyền ghi độc chiếm cho schema upgrade/rollback; lúc này không ai được unlock hay đọc vault.

### 0.2. Tại sao CLI và MCP cùng gắn vào 1 Shared Locked Host?
Nếu `MetaBrain.Cli.exe` và `MetaBrain.Mcp.exe` mỗi process tự mở và giữ key vault riêng, hai bên sẽ ghi đè `manifest.enc` của nhau (split-brain) và MCP sẽ không biết khi nào Owner đã khóa vault. Do đó `InstanceLifecycle.cs#L7-L29` dùng file lock `host.start.lock` và `service-settings.json` để đảm bảo cả CLI và MCP cùng trỏ vào **1 process nền duy nhất (`MetaBrain.Connections.exe`)**: mở/đóng bên này không tắt host mà bên kia đang dùng.

---

## Flow 1.1 — Vault Provision, Unlock, Lease, Key Map & Lock Wipe

**Entrypoints:** `OwnerCliProduct` → `NamedPipeService` → `ServiceRequestHandler` (`vault.provision` / `vault.unlock` / `vault.lock`) → `VaultLifecycle` → `EncryptedVaultStore`

### 1. Why Does This Flow Exist? (Business & Security Context)
- **Mối đe dọa:** Toàn bộ dữ liệu private trên đĩa phải ở dạng ciphertext. Nếu service tự mở khóa lúc boot, không xóa key khỏi RAM khi lock, hoặc xóa key khi request đọc đang chạy dở thì sẽ làm hỏng tính toàn vẹn hoặc rò rỉ dữ liệu.
- **Anti-Swap & Anti-Downgrade:** Không chỉ mã hóa, mọi file ciphertext đều dùng **AES-256-GCM (AEAD)** gắn kèm **AAD (Associated Authenticated Data)** — phần metadata bối cảnh không mã hóa nhưng được băm gộp vào authentication tag. Nếu kẻ xấu hạ `KdfIterations` trong `vault-header.json`, tráo wrapper `recovery` sang `passphrase`, hoặc copy file mã hóa từ `vault A` sang `vault B` / đè `mi-1` lên `mi-2`, phép giải mã sẽ fail tag check ngay (`EncryptedVaultStore.cs#L1449`, `#L2139`).

### 2. Bản đồ đầy đủ các loại Key, Credential & Token

| Loại Key / Token | Cách sinh ra | Lưu trên đĩa ở đâu? | Tồn tại trong RAM khi nào? | Vì sao thiết kế như vậy? |
|---|---|---|---|---|
| **Passphrase** | Owner tự nhập (≥ 12 ký tự) | **Không bao giờ lưu** | Chỉ thoáng qua lúc `Provision`/`Unlock`, xong xóa | Bí mật gốc do con người nhớ. |
| **Recovery Code** | Sinh 32 byte ngẫu nhiên lúc `Provision` (`EncryptedVaultStore.cs#L183-L184`) | **Không lưu trong vault** (hiển thị 1 lần cho Owner tự cất) | Chỉ thoáng qua lúc `Provision`/`Recover` | Đường cứu hộ khi quên passphrase. |
| **WrappingKey (KEK)** | Dẫn xuất từ Passphrase/Recovery bằng **PBKDF2-SHA256 (600.000 vòng + Salt 16B)** | **Không lưu** (chỉ lưu `Salt` + `KdfIterations` trong `vault-header.json`) | Tạo ra rồi `ZeroMemory` ngay trong `finally` (`#L1459`) | PBKDF2 600k vòng làm chậm brute-force; AAD khóa chặt số vòng chống hạ cấp. |
| **DataKey (DEK - 32B)** | Sinh ngẫu nhiên lúc `Provision` (`#L182`) | Lưu **2 bản đã bọc (wrapped)** bằng AES-GCM trong `vault-header.json` | Chỉ nằm ở `VaultLifecycle._dataKey` khi **`unlocked`**. Bị `ZeroMemory` khi `Lock` | **Envelope Encryption:** Đổi passphrase hay recover chỉ cần re-wrap 32B DEK, không mã hóa lại cả vault. |
| **IndexKey (32B)** | Dẫn xuất từ `DataKey` qua **HKDF-SHA256** (`info: "MetaBrain|private-index|v1"`) | **Không bao giờ lưu trên đĩa** (kể cả dạng wrapped) | Tồn tại song song với `_dataKey` trong `unlocked` epoch, bị `ZeroMemory` khi `Lock` | Tách khóa nghiệp vụ: Index là dẫn xuất dựng lại được, không dùng chung key trực tiếp với canonical files. |
| **Grant Token (`mb1_...`)** | Sinh ngẫu nhiên 32B khi Owner bấm Approve | Bản gốc chỉ ghi **1 lần** vào **file DPAPI handoff** (`OwnerTokenHandoff.cs`). Trong `scope-grants.enc` chỉ lưu **SHA-256 `TokenVerifier`** | Không lưu bản gốc trên server | Giống lưu password hash trong DB: giải mã `scope-grants.enc` cũng không lấy lại được token gốc. |
| **Session Token (`mbs1_...`)** | Sinh ngẫu nhiên 32B khi Agent `Redeem` thành công | Phía Agent: lưu trong **file DPAPI session** (`AgentSessionFile.cs`). **Server KHÔNG lưu xuống đĩa** | Server chỉ giữ `AgentSession` (chứa `SessionVerifier`) **trong RAM** (`_sessionsByVerifier`) | Lock hoặc tắt host là toàn bộ session biến mất; không giữ quyền ngầm qua restart. |

### 3. Execution Path Through the Code
1. **Provision (`EncryptedVaultStore.cs#L170-L248`, `VaultLifecycle.cs#L73-L93`):** Sinh `dataKey` + `recoveryBytes`, dùng `WrapDataKey` (`#L1442-L1464`) bọc `dataKey` 2 lần, ghi `vault-header.json`, `manifest.enc`, `vault-format.json` trong `.staging`, rồi `Directory.Move(stage, _root)`.
2. **Unlock (`VaultLifecycle.cs#L95-L138`, `EncryptedVaultStore.cs#L250-L287`):** Đọc `vault-header.json`, kiểm tra `KdfIterations` trong `[100_000..600_000]`, unwrap `dataKey` bằng AES-GCM, giải mã `manifest.enc`, gọi `ReconcileUnpublished`, `BumpUnlockEpochLocked()`, và `DeriveIndexKey`.
3. **Operation Lease (`VaultLifecycle.cs#L179-L191`, `#L1825-L1839`):** Mọi thao tác private mượn `IDisposable` lease qua `TryBeginOperation()` (`_activeOperations++`).
4. **Lock & Drain (`VaultLifecycle.cs#L140-L177`, `#L1903-L1945`):** Bật `_locking = true`, cancel `_lockCancellation` & `_refreshCancellation`, đợi `_activeOperations == 0` qua `TaskCompletionSource`, rồi `ZeroMemory(_dataKey)` & `ZeroMemory(_indexKey)`.
5. **Tách 2 ổ khóa `_stateGate` vs `_contentGate` (`VaultLifecycle.cs#L27-L28`, `#L291-L298`):** `_stateGate` chỉ khóa các cờ RAM tính bằng micro-giây; `_contentGate` khóa việc đọc/ghi đĩa dài hơn. Nhờ vậy khi một luồng đang đọc/backup nặng dưới `_contentGate`, Owner bấm `vault.lock` vẫn lấy được `_stateGate` ngay để bật `_locking = true` và ra lệnh hủy mà không bị deadlock.

### 4. Design Patterns & C# Idioms (Java/Python Bridge)
- **Envelope Encryption (Key Wrapping):** DEK mã hóa dữ liệu, KEK bọc DEK.
- **Resource Lease via `IDisposable` (`using var op = ...`):** Tương đương `try-with-resources` (Java) / `with` (Python), đảm bảo luôn trả lease kể cả khi có exception.
- **Zero-Memory & `Span<byte>`:** Vì `string`/`bytes` của Java/Python là immutable chờ GC dọn, C# dùng `Span<byte>`/`ReadOnlySpan<byte>` thao tác buffer không copy và `CryptographicOperations.ZeroMemory` để xóa sạch key ngay trong `finally`.
- **Async Drain Barrier (`TaskCompletionSource`):** Giống `CompletableFuture` (Java) / `asyncio.Future` (Python).
- **Atomic File Write (`EncryptedVaultStore.cs#L1593-L1614`):** Ghi ra `.<guid>.tmp` với `FileOptions.WriteThrough` + `Flush(true)` rồi `File.Move(..., overwrite: true)`.

---

## Flow 1.2 — IPC, Channel Isolation & Command Dispatch

**Entrypoints:** `MetaBrain.Cli` / `MetaBrain.Mcp` → `WindowsPipeServer` → `NamedPipeService` → `ServiceRequestHandler`

### 1. Why Named Pipes & Tại sao tách 2 kênh (`ControlPipe` vs `AgentPipe`)?
- **Windows Named Pipe (`\\.\pipe\<name>`) vs HTTP `localhost`:** Named Pipe là kênh IPC trong nhân Windows, không mở TCP port nên tránh được tranh port và toàn bộ lớp tấn công trình duyệt (CORS/CSRF/Origin). Quan trọng hơn:
  1. Cờ `PipeRejectRemoteClients` (`WindowsPipeServer.cs#L59`) bắt kernel chặn kết nối từ máy khác.
  2. Hỗ trợ **OS SID Impersonation** (`pipe.RunAsClient` ở `WindowsClientIdentity.cs#L37-L59`) để đọc thẳng `UserSid` của tiến trình khách từ nhân Windows và đối chiếu với `OwnerSid` trước khi đọc dù chỉ 1 byte JSON.
- **Tách 2 Pipe (`ControlPipe` vs `AgentPipe`):** Thực thi **Zero-Trust Transport Isolation**. Danh tính (`PrincipalKind.Owner` vs `PrincipalKind.Agent`) do chính pipe listener quyết định (`NamedPipeService.cs#L536-L538`), không bao giờ lấy từ payload JSON. Hàm `IsOperationAllowedOnChannel` (`#L638-L697`) chặn cứng các lệnh quản trị/owner không cho phép đi qua `AgentPipe` và ngược lại.

### 2. Execution Path Through the Code
1. **Local-Only Named Pipe (`WindowsPipeServer.cs#L17-L72`):** Gọi Win32 `CreateNamedPipeW` với `PipeRejectRemoteClients`; `NamedPipeService.RunAsync` (`#L89-L112`) lắng nghe song song `ControlPipe` và `AgentPipe`.
2. **OS SID Verification (`NamedPipeService.cs#L184-L194`, `WindowsClientIdentity.cs#L37-L97`):** Impersonate ngắn hạn lấy `TokenUser` SID; sai `OwnerSid` → `"unauthorized"`. (Lưu ý: SID chỉ xác thực cùng OS account, không cấp quyền Owner cho `AgentPipe`).
3. **Channel Allowlist & Adaptive Timeouts (`NamedPipeService.cs#L209-L310`, `#L515-L552`):** Kiểm tra `IsOperationAllowedOnChannel`, áp timeout theo nhóm lệnh (mặc định `10s`, rebuild `25m`, snapshot `10m`, workspace `1m`), điều phối qua `BackgroundRefreshGate`, rồi gọi `_handler.HandleAsync`.
4. **Central Dispatcher, Field Smuggling Guard & Blind Audit (`ServiceRequestHandler.cs#L1797-L1889`, `#L1897-L1940`):**
   - `WorkspaceFieldsBelongToOperation` và `rawPreservationFieldsMatchOperation` ngăn caller nhét tham số của lệnh này sang lệnh khác.
   - `RecordOperation` ghi audit outcome cho các lệnh có tác động (pure reads nằm trong `UnauditedOperations` không đẩy audit trail).
   - Nếu văng exception ngoài ý muốn, chỉ log mã `"internal_failure"`, tuyệt đối không ghi `ex.Message` hay stack trace để tránh lộ path/dữ liệu trong log (`#L1820-L1828`).

### 3. Design Patterns & C# Idioms
- **Command Dispatcher / Front Controller (`ServiceRequestHandler` + `ServiceRequest` record):** Toàn bộ hệ thống dùng 1 DTO bất biến `public sealed record ServiceRequest(...)` (giống Java `record` / Python `@dataclass(frozen=True)`) + toán tử `with` để clone khi sửa trường.
- **P/Invoke (`[DllImport]`):** Gọi trực tiếp Win32 DLL (`kernel32.dll`, `advapi32.dll`, `crypt32.dll`).
- **`sealed` by default:** Khóa kế thừa tương tự `final` trong Java.

---

## Flow 1.3 — Scoped Auth Workflow & Ma trận Quyền (Owner vs Agent)

**Entrypoints:** `McpAgentBridge` / `OwnerControlCli` → `ServiceRequestHandler` → `OwnerAccessRequests` / `OwnerScopeGrantAuthority` / `AgentSessionAuthority` → `OwnerTokenHandoff` / `AgentSessionFile`

### 1. Ma trận Quyền hạn (Authority Matrix)
- **Owner (`AuthenticatedContext.ForOwner()`, `AuthenticatedContext.cs#L37`):** Toàn quyền qua `ControlPipe` — quản trị vòng đời vault (`provision`, `unlock`, `recover`, `lock`, `backup`, `restore`, `upgrade`), publish/withdraw catalog, preview/narrow/approve/reject access requests, thu hồi grant/session, đọc/ghi/xóa/purge mọi zone, duyệt proposal & accept relation.
- **Agent (`AuthenticatedContext.ForAgent("agent", "pending")`, `NamedPipeService.cs#L538`):** Mặc định **0 quyền**. Chỉ hoạt động trong 3 biên cứng:
  1. *Không cần session:* xem `published-catalog.json`, gửi `access.request` / `workspace_folder_request`, hỏi trạng thái request, gọi `redeem`.
  2. *Khi có session:* chỉ thực thi đúng tập `AllowedOperations` (`OwnerScopeGrants.cs#L81-L104`) trên đúng danh sách `ResourceId + Revision` đã pin lúc Owner duyệt (tài liệu sửa lên revision mới không tự đọc được).
  3. *Ghi gián tiếp:* chỉ gửi `proposal.create` vào inbox được duyệt (luôn `pending`), `memory.feedback`, hoặc tạo/gỡ relation ở trạng thái `proposed` — không bao giờ tự publish hay cấp quyền.

### 2. Quy trình Auth 7 bước của Agent & Cơ chế bảo vệ
1. **Discovery không cần unlock (`FileCatalogProjectionStore.cs#L6-L25`):** Đọc `published-catalog.json` (chỉ gồm triplet công khai ID/label/description, không chứa body hay path).
2. **Submit Request (`OwnerAccessRequests.cs#L64-L134`):** Agent gửi `agent.access.request` khai báo `catalogIds`, `requestedOperations`, `purpose`, `provider`/`model` → lưu trạng thái `"pending"` vào `scope-grants.enc`. **Request ≠ Quyền.**
3. **Owner Preview (`OwnerAccessRequests.cs#L178-L233`, `ServiceRequestHandler.cs#L12945-L12975`):** Owner xem nội dung thật trên console gắn TTY (redirected stdout fail-closed). Tạo `PreviewId` (TTL 5 phút) ghim chặt `PolicyGeneration` và `UnlockEpoch`.
4. **Owner Approve & Narrowing (`OwnerAccessRequests.cs#L235-L340`, `ServiceRequestHandler.cs#L12990-L13024`):** Owner có thể **thu hẹp** tập resource/operation (mặc định chỉ `resource.read`, cấm nới rộng hơn preview), chốt `ExpiresAtUtc`, và nếu có `provider.egress` phải chốt cứng `Provider`, `Model`, `MaximumCostUsd` (tối đa `$0.25`/job). Sinh `mb1_...`, lưu SHA-256 `TokenVerifier` vào `scope-grants.enc`.
5. **DPAPI Handoff (`OwnerTokenHandoff.cs#L44-L131`):** CLI bọc `mb1_...` bằng Windows **DPAPI (`CryptProtectData`)** kèm entropy `"MetaBrain|owner-token-handoff|v1"` ra file mới (`FileMode.CreateNew`, thư mục non-reparse). Dùng `GCHandle.Alloc(..., GCHandleType.Pinned)` ghim RAM chống GC dời mảng byte khi gọi Win32. Raw token không bao giờ vào log hoặc prompt LLM.
6. **Single-Use Redemption (`McpAgentBridge.cs#L520`, `OwnerControlCli.cs#L8992-L9037`, `AgentSessionAuthority.cs#L21-L152`):**
   - MCP gọi `metabrain_redeem(handoffFile, sessionFile)` chỉ truyền đường dẫn file. CLI tự unprotect lấy `mb1_` gửi lên `AgentPipe`.
   - **Tombstone-Before-Disclosure:** `AgentSessionAuthority.Redeem` kiểm tra `UnlockEpoch`, `PolicyGeneration`, expiry, revocation, rồi **ghi `TokenVerifier` vào `ConsumedTokenVerifiers` xuống `scope-grants.enc` TRƯỚC KHI sinh `mbs1_...`**. Chống double-spend cả khi đua luồng lẫn khi crash giữa chừng.
   - CLI ghi `mbs1_` ra `sessionFile` cũng bọc DPAPI (`SessionPurpose`).
7. **Authorize → Decrypt → Reauthorize (`ServiceRequestHandler.cs#L8641-L8723`):**
   - Với `agent.resource.read`: kiểm tra quyền lần 1 (`AuthorizeSession`) → giải mã AES-GCM từ `EncryptedVaultStore` (từ chối nếu là `RegisteredSource`) → load lại `scope-grants.enc` và **kiểm tra quyền lần 2** ngay trước khi trả `ServiceReply` (**TOCTOU Guard** chống việc Owner vừa revoke/lock ngay lúc đang giải mã) → `ZeroMemory(snapshot)` trong `finally`.
   - Mọi thay đổi ở Owner (revoke grant/session, sửa collection tăng `PolicyGeneration`, hay `vault.lock` tăng `UnlockEpoch`) lập tức vô hiệu hóa toàn bộ session liên quan.
