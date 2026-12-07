# Stage 2 — Epistemic Knowledge Core & Relations

> **Mục tiêu Stage 2:** Hiểu cách Meta Brain bảo vệ **tính toàn vẹn nhận thức (epistemic integrity)** — tách 6 trục thay vì 1 trường `confidence` mơ hồ, chống Mass Assignment qua 3 lớp DTO, OCC + Copy-on-Write tận đĩa, khóa cứng `PreserveAttribution`, idempotency & crash recovery không cần journal phụ cho proposal review, mô hình thời gian giữ nguyên độ mơ hồ, và đồ thị quan hệ có kiểm soát chu trình DAG.

Sơ đồ tương tác: [Stage-2 Sequence Diagram](stage-2-sequence-diagram.html)

## Flow 2.1 — Tách 6 trục nhận thức, Boundary DTO, OCC & Attribution Immutability

**Entrypoints:** `ServiceRequestHandler` (`memory.create` / `memory.revise` / `memory.import` / `memory.read`) → `MemoryItemService` → `MemoryEnvelopeCodec` / `MemoryItemValidator` → `EncryptedVaultStore.WriteResource`

### 1. Why Does This Flow Exist? (Business & Epistemic Context)
- **Không gộp các khái niệm khác bản chất vào một con số `confidence`:** Cùng một câu *"Redis hay bị OOM khi cache key không TTL"* có thể là lời phỏng đoán của AI, kết quả chạy benchmark, câu hỏi mở, hoặc quyết định đã xác nhận của chủ sở hữu. Trộn làm một khiến tri thức tích lũy qua thời gian bị "ảo giác hóa".
- **Tách ranh giới bảo mật (`ZoneId`) khỏi phân loại (`CollectionId`):** `ZoneId` nằm trong envelope để khóa quyền đọc/ghi; `CollectionId` nằm hoàn toàn bên ngoài (`CollectionViewAuthority`) chỉ để nhóm chủ đề, nên gán item vào collection không bao giờ tự sinh quyền truy cập.
- **Chống Mass Assignment & Lost Update:** Không tin payload JSON từ caller (tránh client tự chèn `executor: "owner"`, `revision: 99`, hay đổi zone); đồng thời hai luồng sửa cùng một item không được âm thầm ghi đè mất công sức của nhau.

### 2. Bảng 6 trục nhận thức độc lập (`MemoryItems.cs#L26-L90`)

| Trục | Enum / Kiểu | Trả lời câu hỏi gì? | Giá trị thực tế trong code |
|---|---|---|---|
| 1. **Loại tri thức** | `MemoryKind` (`#L26`) | Phát biểu này thuộc loại nào? | `Claim`, `Observation`, `Question`, `Hypothesis`, `Decision`, `Lesson`, `Procedure`, `Synthesis`, `Preference`, `Intention` |
| 2. **Tác giả gốc** | `SpeakerRole` (`Author`, `#L41`) | Ai là người nói/viết ý này ban đầu? | `User`, `Assistant` (AI), `Tool` (kết quả chạy lệnh), `External` (nguồn ngoài) |
| 3. **Người thực thi ghi** | `ExecutorKind` (`#L50`) | Ai bấm nút lưu/thực thi vào vault? | `Owner`, `Agent`, `StructuringJob` *(luôn lấy từ `AuthenticatedContext`, client không tự khai)* |
| 4. **Cách hình thành** | `CreationMethod` (`#L58`) | Nội dung ra đời bằng cách nào? | `DirectWrite`, `VerbatimExtract`, `Paraphrase`, `Synthesis` |
| 5. **Mức bằng chứng** | `EvidenceLevel` (`#L67`) | Mức căn cứ tới đâu? | `Unverified`, `ReportedSource`, `UserConfirmed`, `ExperimentalObservation` |
| 6. **Tầng trừu tượng** | `AbstractionLevel` (`#L76`) | Cụ thể hay khái quát? | `L0` (sources) → `L1` (concrete) → `L2` (lesson/pattern) → `L3Plus` (tổng hợp; tầng cao không tự đúng hơn) |

#### Ràng buộc chéo bắt buộc trong `MemoryItemValidator.ValidateProposedItem` (`MemoryItems.cs#L275-L322`)
1. **AI/Tool không bao giờ tự nhận `UserConfirmed` (`#L313-L316`):** Nếu `Evidence == UserConfirmed` thì `Author` **bắt buộc** phải là `SpeakerRole.User`.
2. **Câu hỏi luôn phải `Unverified` (`#L318-L321`):** `Kind == Question` bắt buộc `Evidence == Unverified` — câu hỏi chỉ được giải quyết qua `Lifecycle` (`QuestionState.Resolved`), không tự bịa bằng chứng.
3. **Không field nào được lén để `Unknown` (`#L279-L302`):** Toàn bộ `Kind`, `Author`, `CreationMethod`, `Evidence`, `Level` trong draft phải được chỉ định rõ (hoặc từ chối).

### 3. Execution Path: 3 lớp DTO → OCC/CoW → `PreserveAttribution`
1. **3 lớp DTO chống Mass Assignment (`MemoryItems.cs#L111-L164`):**
   - **`MemoryItemDraft` (Input từ caller, `#L111-L122`):** Chỉ chứa nội dung & metadata được phép nhập (`Kind`, `Author`, `CreationMethod`, `Evidence`, `Level`, `Title`, `Body`, `Sources`, `OccurredAtUtc`, `RecordedAtUtc`, `Applicability`). **Không có** `Id`, `ZoneId`, `Executor`, `SchemaVersion`, `Revision` — JSON gửi thừa các trường này bị bỏ qua.
   - **`StoredMemoryEnvelope` (Thứ được mã hóa xuống đĩa, `#L128-L143`):** Do `MemoryItemService.Write` (`MemoryItemService.cs#L150-L165`) tự lắp trên server: `Id`/`ZoneId` từ param đã duyệt, `Executor` từ `AuthenticatedContext` (`#L156`), `RecordedAtUtc` bắt buộc UTC (`Offset == TimeSpan.Zero`, `#L145`). *Đặc biệt:* `StoredMemoryEnvelope` **không chứa `Revision`** bên trong — `Revision` nằm tập trung ở `VaultManifest` và gắn vào AAD của file ciphertext.
   - **`MemoryItem` (Output trả caller, `#L148-L164`):** Khi `Read` (`MemoryItemService.cs#L213-L214`), server giải mã `StoredMemoryEnvelope` rồi ghép thêm `liveRevision` từ `VaultManifest`.
2. **Chốt chặn `PreserveAttribution` (`MemoryItemService.cs#L133-L136`, `#L274-L311`):**
   - Chạy mỗi khi `expectedRevision >= 1` (`Revise`). Server đọc thẳng `StoredMemoryEnvelope` hiện tại trên đĩa (`store.ReadContent(resourceId, null)`).
   - **Nếu `stored.Author == SpeakerRole.User` (`#L281-L286`):** User được phép sửa tự do phát ngôn của chính mình, kể cả nâng `Evidence` lên `UserConfirmed`.
   - **Nếu `stored.Author != SpeakerRole.User` (tức `Assistant`, `Tool`, `External`, `#L288-L294`):** `draft.Author`, `draft.CreationMethod` và `draft.Evidence` **bắt buộc giữ nguyên y hệt bản đang lưu**! Owner vẫn sửa được `Title`, `Body`, `Kind`, `Level`, `Sources`, `Applicability`, nhưng **không thể "tẩy trắng" nhãn AI/Tool thành lời User viết**.
3. **Optimistic Concurrency (OCC) & Copy-on-Write tận đĩa (`MemoryItemService.cs#L17-L41`, `EncryptedVaultStore.WriteResource#L1242-L1301`):**
   - `Create` truyền `expectedRevision: 0` (chỉ thành công khi resource chưa tồn tại). `Revise` truyền `expectedRevision >= 1`.
   - Trong `WriteResource` dưới khóa `_contentGate` (`VaultLifecycle.cs#L1810`):
     1. **Khóa Zone bất biến (`#L1257`):** Nếu resource đã nằm ở `zone A`, ghi `Revise` với `zone B` bị từ chối ngay (không thể lén chuyển zone).
     2. **Kiểm tra CAS (`#L1262-L1266`):** `liveRevision != expectedRevision` → ném `ManagedResourceUnavailableException` (fail closed, không ghi đè).
     3. **Shadow Paging / Copy-on-Write (`#L1268-L1299`):** Sinh `StorageName` ngẫu nhiên mới + `liveRevision + 1` → ghi & mã hóa file `.mbv` mới trước (`WriteResourceFile`, `#L1278`) → commit nguyên tử `manifest.enc` mới (`WriteManifest`, `#L1286`, tăng `manifest.Revision + 1`) → sau khi manifest đã an toàn xuống đĩa mới xóa file `.mbv` cũ (`TryDeleteCiphertext`, `#L1297`). Nếu sập nguồn trước bước 2, người đọc vẫn thấy bản cũ và lần Unlock sau `ReconcileUnpublished` tự dọn file `.mbv` mồ côi.

### 4. Design Patterns & C# Idioms (Java/Python Bridge)
- **DTO Boundary Separation (`Draft` → `Stored` → `ReadModel`):** Cắt đường Mass Assignment và tách vòng đời `Revision` ra `VaultManifest` để CAS không cần đọc lại body cũ.
- **OCC + Shadow Paging:** Dùng `expectedRevision` ở Application + Copy-on-Write `.mbv` → atomic `manifest.enc` ở Storage.
- **Nullable Value Types (`MemoryKind?`, `long?`):** Trong C#, enum là value type (mặc định bằng 0, không thể null). Thêm `?` biến thành `Nullable<T>` (tương đương `Optional<T>` nhưng nhẹ hơn), giúp phân biệt rõ *"caller không truyền trường này"* (`null`) với *"truyền `0` (`Unknown`)"*.

---

## Flow 2.2 — Idempotent Agent Proposals & Crash-Resumable Owner Review

**Entrypoints:**
- Agent: `ServiceRequestHandler` (`agent.propose`) → `ProposalService`
- Owner: `ServiceRequestHandler` (`owner.proposal.publish` / `owner.proposal.reject`) → `ProposalReviewService`

### 1. Why Does This Flow Exist?
- **Agent không bao giờ được ghi thẳng vào tri thức chính:** Agent chỉ được nộp đề xuất (`prop-...`) vào một inbox riêng đã được duyệt; chỉ hành động tường minh của Owner mới chuyển được đề xuất thành `MemoryItem` chính thức.
- **Chống tạo bản sao khi retry (Idempotency) & chống đụng độ giữa các Grant:** Khi MCP client bị timeout và gửi lại request, hệ thống phải nhận ra đó là cùng một lời đề xuất. Ngược lại, nếu dùng cùng `idempotencyKey` nhưng tráo nội dung khác, hoặc hai grant khác nhau tình cờ dùng trùng key, hệ thống không được trộn lẫn hay ghi đè.
- **Crash-safe review không cần Write-Ahead Log (WAL) phụ:** Duyệt một proposal đụng tới 2 bản ghi mã hóa tách biệt: (1) ghi/sửa `MemoryItem` (`mi-*`), và (2) ghi quyết định `Published`/`Rejected` vào `LifecycleRecord` (`lc-*`). Nếu máy tắt giữa bước (1) và bước (2), lần bấm retry tiếp theo phải tự nối tiếp mượt mà, không tạo bản sao và không báo conflict giả.

### 2. Execution Path: Phía Agent (`ProposalService.cs` & `Proposals.cs`)
1. **Validation & Tách "lời khai" khỏi "chứng cứ" (`Proposals.cs#L210-L264`, `ProposalService.cs#L63-L75`):**
   - Server tự đóng dấu `recordedAtUtc = DateTimeOffset.UtcNow` **trước** khi validate, nên agent không thể lùi/tiến ngày ghi.
   - Lấy `zone` từ inbox đích (`store.TryGetZone`) — inbox chưa đăng ký thì fail closed.
   - **Chặn `UserConfirmed` (`Proposals.cs#L260-L263`):** Đường agent bị cấm tuyệt đối không được gán `draft.Item.Evidence == UserConfirmed`. Ngay cả trường `draft.UserConfirmed` ở ngoài vỏ draft cũng chỉ được lưu lại thành `ClaimedUserConfirmed` (`ProposalService.cs#L97`) — tức *"agent khai rằng user đã xác nhận"*, chứ không nâng cấp bằng chứng.
   - Nếu là `ProposalKind.Revise`, gọi `VerifySubjectPrecondition` (`#L204-L217`) chứng minh subject đang tồn tại ở đúng `SubjectRevision`.
2. **Deterministic Proposal ID (`ProposalValidator.DeriveProposalId`, `Proposals.cs#L352-L368`):**
   ```text
   proposalId = "prop-" + SHA256( "prop-" + grantId + "|" + destinationResourceId + "|" + idempotencyKey )
   ```
   - **Tại sao đưa `grantId` vào công thức?** Vì mỗi grant là một biên ủy quyền độc lập. Hai grant khác nhau cùng gửi `idempotencyKey = "k1"` vào cùng một inbox sẽ ra **2 ID khác nhau** — không đè nhau và cũng không đọc trộm được proposal của grant kia. Nhưng trong **cùng một grant** (kể cả sau retry, đổi session `mbs1_`, hoặc restart host), key `"k1"` luôn trỏ về đúng một `prop-...`.
3. **Semantic Payload Hash (`ComputePayloadHash`, `Proposals.cs#L378-L396`):**
   - Băm SHA-256 toàn bộ `StoredProposal` nhưng **cố tình xóa trống `PayloadHash = ""` và `RecordedAtUtc = default` (ở cả vỏ ngoài lẫn `Item` bên trong)** trước khi băm.
   - **Tại sao phải bỏ `RecordedAtUtc`?** Vì `RecordedAtUtc` do server đóng dấu lúc nhận request; nếu 5 giây sau client retry thì `UtcNow` đã đổi. Bỏ timestamp khỏi hash giúp hash chỉ đại diện thuần túy cho **nội dung ngữ nghĩa** của đề xuất.
4. **Create-Only CAS & Replay Check (`ProposalService.cs#L106-L127`):**
   - Gọi `store.WriteContent(proposalId, zone, payload, expectedRevision: 0)`.
   - Nếu ID đã tồn tại (`ManagedResourceUnavailableException`): đọc lại bản đang lưu so khớp `IdempotencyKey` và `PayloadHash`:
     - **Khớp cả 2:** Trả về nguyên bản đã lưu (giữ nguyên `RecordedAtUtc` của lần ghi đầu — *safe idempotent replay*).
     - **Khác `PayloadHash`:** Báo lỗi xung đột (*same key, different payload*), tuyệt đối không ghi đè.

### 3. Execution Path: Phía Owner Review (`ProposalReviewService.cs`)
1. **Đọc đúng revision & giữ nguyên nguyên trạng `prop-...` (`#L56-L59`, `#L87`, `#L187-L213`):**
   - Owner phải truyền `expectedProposalRevision` (đúng phiên bản vừa mở đọc trên màn hình).
   - **Bản ghi `prop-...` gốc không bao giờ bị sửa** khi Publish hay Reject, giúp giữ nguyên vết đối chiếu của AI.
   - Owner được sửa nội dung (`Title`, `Body`, `Kind`, `Level`, `Sources`...) trước khi Publish, nhưng `RequireProposalAttribution` (`#L187-L196`) và `RequireSubjectAttribution` (`#L204-L213`) cấm đổi `Author`, `CreationMethod`, `Evidence`.
2. **Pre-check State Machine trước khi ghi (`#L92-L96`, `#L140-L144`, `#L421-L424`):**
   - Kiểm tra trước xem `lc-<itemId>` có nhận được act mới không (`CanRecord`: chưa có record, đang ở `Proposal`, hoặc đã đúng trạng thái đích). Nếu item đã bị `Withdrawn`, chặn ngay từ đầu trước khi chạm vào `MemoryItem`, tránh tạo trạng thái nửa vời.
3. **Đích ghi khác nhau giữa `Publish` và `Reject` (`#L133`, `#L153-L155`):**
   - `Publish` của `Create` proposal → ghi vào `mi-<proposalId>` (`ReviewedItemIdFor`).
   - `Publish` của `Revise` proposal → `Revise` thẳng lên `SubjectResourceId` tại đúng `SubjectRevision` đã pin.
   - **`Reject` của `Revise` proposal (`#L133`, `#L146`):** **Tuyệt đối không chạm vào `SubjectResourceId`!** Nội dung đề xuất bị từ chối được ghi vào `mi-<proposalId>` ở trạng thái `Rejected` kèm rationale; item gốc vẫn giữ nguyên revision, nội dung và trạng thái `Published` của nó.
4. **Crash-Resumable Two-Step Execution (`WriteReviewItem` `#L222-L271` + `HoldsReviewedContent` `#L329-L366` + `Decide` `#L441-L479`):**
   - **Bước 1 (`WriteReviewItem`):** Nếu `Revise` thấy `live.Revision > pinned` (hoặc `Create` thấy `mi-<proposal>` đã tồn tại) — tình huống xảy ra khi lần bấm trước đã ghi xong `mi-*` rồi crash trước Bước 2 — hệ thống gọi `HoldsReviewedContent` so sánh từng trường ngữ nghĩa giữa bản đang trên đĩa với `ExpectedEnvelope` (lại **bỏ qua `RecordedAtUtc`** tương tự `ComputePayloadHash`!).
     - **Khớp từng trường:** Hiểu rằng chính lần chạy trước vừa ghi xong Bước 1 → trả về `live.Item` để đi tiếp thẳng sang Bước 2!
     - **Lệch nội dung:** Tức là có người khác đã sửa item sang nội dung khác (hoặc Owner đổi ý sửa draft khác khi retry) → fail closed, không ghi đè.
   - **Bước 2 (`Decide`):** Tạo `lc-<itemId>` nếu chưa có, chuyển `Proposal` → `Published`/`Rejected` (trả `Applied = true`). Nếu đã ở đúng trạng thái đích rồi thì trả `(record, Applied = false)` — bấm retry lần nữa hoàn toàn vô hại.

### 4. Design Patterns & C# Idioms
- **Deterministic Keyed Idempotency:** Kết hợp khóa dẫn xuất từ `(grantId, destination, idempotencyKey)` + `PayloadHash` (loại bỏ server timestamp) để phân biệt *safe retry* vs *conflict*.
- **Content-Addressed Crash Resumption (`HoldsReviewedContent`):** Thay cho Saga/WAL table giữa 2 file mã hóa, dùng phép đối chiếu ngữ nghĩa của kết quả Bước 1 để nối tiếp an toàn sang Bước 2.
- **Tuple Deconstruction (`(var record, var applied) = Decide(...)`):** Trong C#, hàm có thể trả về ValueTuple gọn nhẹ kèm tên trường `(LifecycleRecord Record, bool Applied)` (giống trả tuple `return record, True` trong Python nhưng có kiểm tra kiểu tĩnh như Java).

---

## Flow 2.3 — Lifecycle, Temporal Precision, Retention & Recall Policy

**Entrypoints:** `ServiceRequestHandler` (`lifecycle.*`, `owner.recall.*`) → `LifecycleService` / `RecallPolicyService` → `Lifecycle.cs` / `OwnerRecallPolicy.cs`

### 1. Why Does This Flow Exist? & Giải nghĩa thuật ngữ (`DomainIdentifiers`, `MemoryItems.cs#L595-L796`)
Trước khi đi vào code, cần nắm 4 khái niệm vì cả `LifecycleService` lẫn `RecallPolicyService` đều xoay quanh chúng:
- **Mô hình "1 Vault chung, phân tách bằng Tiền tố ID" (`DomainIdentifiers`):** Trong Meta Brain, tất cả mọi loại dữ liệu đều nằm chung trong 1 `EncryptedVaultStore` và được liệt kê trong 1 bảng mục lục mã hóa (`manifest.enc`). Để biết 1 record là loại gì mà **không cần giải mã nội dung bên trong**, hệ thống dùng tiền tố ID cố định: `prop-` (proposal), `rel-` (relation), `lc-` (lifecycle), `arc-` (archive), `ann-` (cognitive annotation), `mi-` (memory item từ proposal), `fb-` (feedback)...
- **`Passage Annotation` (`ann-...`, hay còn gọi là `CognitiveAnnotation`):** Là một bản ghi chú thích nhận thức gắn vào **1 đoạn văn bản (passage) cụ thể bên trong một file Workspace** (sẽ học kỹ ở Stage 3). Ví dụ: bạn mở file ghi chú dự án trong Workspace, bôi đen 1 đoạn rồi gắn nhãn *"đây là Ý định / Thói quen"* — đoạn gắn nhãn đó tạo ra 1 record `ann-...`.
- **`Subject` (`subjectResourceId`):** Đơn giản là **"đối tượng gốc đang được gắn vòng đời hoặc chính sách gợi ý lên"**. Theo `IsLifecycleSubject` (`MemoryItems.cs#L736-L737`), `Subject` chỉ có thể là **1 trong 2 thứ**: (1) một **`MemoryItem`** (mảnh tri thức độc lập, vd `note-redis` hoặc `mi-prop-...`), hoặc (2) một **`Passage Annotation` (`ann-...`)**. Các record phụ như `prop-`, `rel-`, `lc-` không phải Subject (không gắn vòng đời lên chính cái vòng đời).
- **`lc-<subjectId>` & `arc-<subjectId>-r<revision>`:** `lc-` (*Lifecycle*) là bản ghi trạng thái vòng đời gắn với subject đó (vd `lc-note-redis`); còn `arc-` (*Archive*) là bản chụp bất biến lưu lại nội dung cũ của subject ở đúng một `revision` trước khi nó bị ghi đè bởi bản mới (vd `arc-note-redis-r1`).
  - *Ví dụ cụ thể:* Bạn tạo ghi chú `note-redis` (Revision 1: *"Có nên tăng RAM Redis?"*). Lúc này `note-redis` chính là **Subject**. Trạng thái `Open/Resolved` của nó được tách sang file **`lc-note-redis`** để khi bạn đóng câu hỏi, nội dung gốc `note-redis` không bị tăng revision oan. Còn vì `EncryptedVaultStore.WriteResource` mặc định xóa file mã hóa cũ khi bạn sửa lên Revision 2, nếu muốn giữ nguyên bản Revision 1 để đối chiếu sau này, lệnh `RetainRevision` sẽ sao chép bản 1 sang file bất biến **`arc-note-redis-r1`** và ghi con trỏ vào `lc-note-redis`.

Bài toán nghiệp vụ cần giải quyết:
- **Sự thật về thời gian:** Ký ức con người thường mơ hồ (*"quý 2 năm 2025"*, *"tháng 5"*, hoặc hoàn toàn `Unknown`). Nếu ép mọi thứ thành `DateTime` chính xác tới giây (vd tự bịa thành `2025-05-01T00:00:00Z`) hoặc lấy ngày gõ ghi chú làm ngày sự kiện xảy ra thì lịch sử bị bóp méo (R26).
- **Nhắc nhở ≠ Hoàn thành, và AI trả lời ≠ Đóng câu hỏi:** Một câu trả lời của AI chỉ *addresses* câu hỏi (`QuestionState.Open` chỉ chuyển sang `Resolved` khi có hành động tường minh kèm lý do); một thông báo nhắc nhở (`Notified` / `Acknowledged`) không bao giờ đồng nghĩa với việc ý định đã làm xong (`IntentionState.Done`).
- **Tách "độ ưu tiên gợi ý" khỏi "nội dung & index":** Owner muốn ghim (`Pin`), hạ bậc (`Demote`), hay cất gọn (`Archive`) một ghi chú trong tìm kiếm mà **không** làm thay đổi nội dung, revision hay bắt phải rebuild lại toàn bộ Private Index.

### 2. Execution Path: Lifecycle State Machine (`LifecycleService.cs` & `Lifecycle.cs`)
1. **1 Subject = Tối đa 1 bản ghi đa chiều `lc-<subjectId>` (`LifecycleService.cs#L51-L123`):**
   - ID dẫn xuất cứng thành `lc-<subjectId>` (`DomainIdentifiers.LifecycleIdFor`), tạo với `expectedRevision: 0` → một memory item hoặc passage annotation không thể có 2 lifecycle record đối nghịch nhau.
   - **Khởi tạo từ server, cấm client tự đặt trạng thái đầu (`Lifecycle.cs#L271-L287`, `LifecycleService.cs#L87-L89`):** Client gửi `LifecycleDraft` (chỉ có method, reason, temporal stamps). Server tự suy trạng thái đầu từ `SubjectKind`:
     - `Publication`: `MemoryItem` bắt đầu ở `Proposal` (riêng `PassageAnnotation` giữ `Unknown` vì không qua catalog publish).
     - `Question`: `QuestionState.Open` (nếu `SubjectKind == Question`).
     - `Intention`: `IntentionState.Pending` (nếu `SubjectKind == Intention`).
2. **Các chiều trạng thái độc lập trong `StoredLifecycleRecord` (`Lifecycle.cs#L324-L350`, `LifecycleService.cs#L176-L320`):**
   - **Publication:** `Proposal → Published / Rejected / Withdrawn` (và `RePropose` quay về `Proposal`).
   - **Question:** `Open → Resolved → Reopened`.
   - **Intention & Notification Markers (`Lifecycle.cs#L172-L184`, `LifecycleService.cs#L291-L295`):** `Pending → Done / Cancelled / Superseded` (phải chỉ rõ `ReplacementResourceId`, cấm tự supersede chính nó `#L247`). Hai cờ `Notified` và `Acknowledged` nằm tách riêng trên cùng record — **không bao giờ tự biến `Pending` thành `Done`!** Khi Owner đổi `IntentionDueAt` hoặc `ContextTrigger`, `Notified`/`Acknowledged` tự động reset về `false` (`#L291-L294`) để lịch nhắc mới chạy lại sạch sẽ.
   - Mọi transition đều kiểm tra `expectedRevision`, kiểm tra `SubjectKind` không bị đổi bất thường (`#L222-L225`), và append lịch sử bất biến có giới hạn (`History`).
3. **Crash-Resumable Revision Retention (`RetainSubjectRevision`, `LifecycleService.cs#L382-L437`, `#L329-L360`):**
   - Khi chạy act có giữ bản lịch sử (như `RetainRevision`), server sao chép nguyên văn envelope đang sống ở `(subjectId, revision)` sang một resource archive bất biến `DomainIdentifiers.ArchiveIdFor(subjectId, revision)` (`expectedRevision: 0`), rồi mới ghi con trỏ vào `lc-<subjectId>.RetainedRevisions`.
   - **Chống sập nguồn giữa chừng (`#L407-L419`):** Nếu lần trước ghi xong file archive rồi crash trước khi kịp cập nhật `lc-...`, lần chạy lại thấy `liveArchive is not null`, đọc lại file archive xác minh đúng `Id` & `ZoneId` rồi nhận lại vào `RetainedRevisions` thay vì nhân đôi hay báo lỗi.

### 3. Execution Path: Thời gian trung thực & Trigger ngữ cảnh (`Lifecycle.cs#L15-L225`)
1. **`TemporalStamp` giữ nguyên độ hạt & múi giờ (`Lifecycle.cs#L15-L40`):**
   - Dùng `TimestampPrecision` (`Unknown`, `Exact`, `Day`, `Month`, `Quarter`, `Year`) + `TimeZoneOffsetMinutes`. Chỉ `Exact` mới mang `InstantUtc`; mức `Month`/`Quarter`/`Year` chỉ lưu `LocalYear`/`LocalMonth`/`LocalQuarter`, tuyệt đối không tự điền ngày mùng 1 để giả làm `InstantUtc`.
2. **`IntentionTimeTrigger.TryParse` — Strict Lexer (`Lifecycle.cs#L47-L142`):**
   - Kiểm tra thủ công từng ký tự đúng chuẩn `YYYY-MM-DDTHH:MM:SS[.fffffff](Z|±HH:MM)` (kể cả biên `hours <= 14`, `minutes <= 59`, `14 => 00`) rồi mới gọi `DateTimeOffset.TryParse(..., CultureInfo.InvariantCulture)` — tránh hoàn toàn việc parser mặc định của OS đoán sai chuỗi ngày tháng theo locale.
3. **`IntentionContextTrigger` (`Lifecycle.cs#L190-L225`):**
   - Trigger gắn với `(Project, Task)`. Phải có ít nhất 1 trong 2 nhãn (`Project` hoặc `Task`), nhãn còn lại `null` nghĩa là không ràng buộc trục đó, và nếu `Enabled == false` thì không bao giờ khớp.

### 4. Execution Path: Recall Policy tách khỏi Content & Index (`OwnerRecallPolicy.cs`, `RecallPolicyService.cs`)
1. **4 mức `RecallDisposition` (`OwnerRecallPolicy.cs#L24-L48`):**
   - `Normal` (mặc định khi chưa từng quyết định), `Demoted` (vẫn tìm thấy nhưng xếp dưới), `Pinned` (ưu tiên hàng đầu và **được bảo vệ**: không thể `Demote` hoặc `Archive` thẳng nếu chưa gỡ bảo vệ trước), `Archived` (ẩn khỏi gợi ý mặc định nhưng **không bao giờ xóa**: vẫn đọc được trực tiếp bằng ID và `Restore` lại được).
2. **Lưu tách tại `recall-policy.enc` (`OwnerRecallPolicy.cs#L100-L120`, `RecallPolicyService.cs#L41-L144`):**
   - Chỉ `PrincipalKind.Owner` mới được gọi `Apply`/`Read`/`List` (`RequireSubject` xác nhận item hoặc passage annotation còn tồn tại).
   - **Lợi ích kiến trúc cực lớn:** Vì `OwnerRecallPolicyState` nằm ở `recall-policy.enc` (ngoài `manifest.enc` và ngoài `StoredMemoryEnvelope`), thao tác `Pin`/`Demote`/`Archive` **có hiệu lực ngay ở truy vấn tìm kiếm kế tiếp mà không tăng `Revision` của item và không làm stale Private Index**! Đồng thời, việc đọc 1 item nhiều lần không bao giờ tự thay đổi `RecallDisposition`.

### 5. Design Patterns & C# Idioms
- **`TimeProvider` Abstraction (`LifecycleService.cs#L40-L43`):** API chuẩn của .NET 8/10 (tương đương `java.time.Clock`) cho phép inject thời gian giả lập khi test trigger/validity.
- **Hand-Rolled Strict Lexer over Lenient Stdlib Parser:** Tự kiểm từng byte/ký tự cấu trúc ISO-8601 trước khi gọi `DateTimeOffset.TryParse`.
- **Switch Expressions & Pattern Matching (`LifecycleService.cs#L264-L277`, `#L477`):** `act switch { Case1 => ..., Case2 when guard => ..., _ => ... }` gọn hơn `switch` truyền thống của Java và được compiler kiểm tra tính đầy đủ (exhaustiveness).
- **Index-from-end `^1` (`LifecycleService.cs#L423`):** `retained[^1]` truy cập phần tử cuối mảng (giống `retained[-1]` trong Python; trong Java phải viết `retained[retained.length - 1]`).

---

## Flow 2.4 — Explicit Relations, Pinning & Constrained DAG

**Entrypoints:** `ServiceRequestHandler` (`relation.*`, `agent.relation.*`) → `RelationService` → `Relations.cs`

### 1. Why Does This Flow Exist? & Giải nghĩa thuật ngữ
Trước khi đọc code, hình dung một ví dụ cụ thể: bạn có kết luận `mi-ket-luan` ("Dùng Redis cần bật TTL") được rút ra từ log/báo cáo `src-benchmark-v1` (Revision 1). Liên kết giữa 2 thứ đó được lưu thành **1 bản ghi riêng mang tiền tố `rel-...`** nằm chung trong `EncryptedVaultStore`:
- **`Endpoint` (`From` / `To`, `Relations.cs#L162-L167`):** Hai đầu của mũi tên liên kết. Một `RelationEndpoint` ghi rõ: `ResourceId`, `EndpointKind` (có thể là `MemoryItem`, `RegisteredSource`, hoặc trên đường Owner là `WorkspaceFile` / `WorkspaceFolder` / `WorkspacePassage`), `Revision` tại thời điểm nối, và tùy chọn `Span` / `WorkspacePin` (SHA-256 của đoạn trích).
- **Vì sao phân biệt `related_to` với `supports` / `derived_from`?** Trong RAG/embedding hay nhầm *"2 đoạn giống nghĩa nhau"* (`related_to`) thành *"đoạn A chứng minh đoạn B"* (`supports`). Meta Brain cấm suy diễn ngầm kiểu đó: mọi liên kết phải khai báo tường minh loại gì và ai tạo.
- **`EvidenceSide` vs `DependentSide` (`Relations.cs#L931-L943`):** Trong mũi tên `mi-ket-luan --[DerivedFrom]--> src-benchmark-v1`, đầu cung cấp bằng chứng (`To`, tức `src-benchmark-v1`) gọi là **`EvidenceSide`**, còn đầu phụ thuộc vào bằng chứng đó (`From`, tức `mi-ket-luan`) gọi là **`DependentSide`**. Khi `src-benchmark-v1` bị sửa lên Revision 2, hệ thống tự biết `mi-ket-luan` cần xem lại (`NeedsReview`), nhưng **không tự sửa kết luận của bạn**.
- **`Retracted` vs `Rejected` (`Relations.cs#L47-L54`):** `Rejected` là Owner từ chối một đề xuất nối link; còn `Retracted` là gỡ bỏ (`unlink`) một link đã tồn tại trước đó — tách riêng để khi hoàn tác (`Relink`), hệ thống đưa link quay lại trạng thái `Proposed` chờ duyệt lại chứ không tự bật lại thành `Accepted` hay hồi sinh link đã bị `Rejected`.

### 2. Execution Path Through the Code
1. **7 loại quan hệ & Quy tắc tạo từ Agent (`Relations.cs#L13-L86`, `RelationService.cs#L81-L182`):**
   - **7 `RelationKind`:** `RelatedTo` (liên quan), `DerivedFrom` (rút ra từ), `Supports` (ủng hộ), `Contradicts` (mâu thuẫn), `Supersedes` (thay thế), `AppliesTo` (áp dụng cho), `Addresses` (trả lời/đề cập tới câu hỏi).
   - **Bất biến sau khi tạo (`Relations.cs#L189-L196`):** Khi chuyển trạng thái (`Accept` / `Reject` / `Unlink` / `Relink`), caller chỉ được gửi lý do (`RelationTransitionDraft`); `From`, `To`, `Kind` và `Reason` gốc bị khóa vĩnh viễn để một link không bị âm thầm tráo đầu này sang tài liệu khác.
   - **Agent link (`CreateAgentLink`, `#L81-L114`):** Server tự sinh ID `rel-...`, lấy `ZoneId` từ endpoint `From`, ép `forceProposed: true` (Agent không bao giờ tự accept link), và giữ nguyên lời khai của Agent vào mảng `RequestEvidence` (`ExecutorKind.Agent`) mà không biến nó thành xác nhận của Owner.
   - **Hoàn tác an toàn (`Relink` / `RelinkAgent`, `#L160-L182`):** Phục hồi một link `Retracted` luôn trả về `Proposed`, không bao giờ tự quay lại `Accepted`.
2. **Constrained DAG Cycle Check (`EnsureNoCycle`, `RelationService.cs#L976-L1032`):**
   - Chạy dưới khóa `RelationMutationGate` (`#L61`), chỉ áp dụng khi `RelationSemantics.ConstrainsCycles(kind)` đúng (`Relations.cs#L922-L924`: tức hợp của **`DerivedFrom` ∪ `Supersedes`**). Các loại như `RelatedTo` được phép tạo vòng lặp giữa 2 endpoint khác nhau.
   - **Vì sao kiểm cả cạnh `Rejected` và `Retracted` (`#L991`)?** Để sau này nếu Owner bấm `Relink` một cạnh cũ thì không vô tình tạo chu trình.
   - **Tách nút đồ thị (`CycleIdentityOf`):** Mọi passage trên cùng 1 file quy về ID file cha (`logical resource ID`), rồi chạy **DFS (`Stack` + `HashSet`)** xuất phát từ `To` xem có đi ngược tới `From` được không; nếu chạm `From` → ném `RelationCycleException` (`relation_cycle`).
3. **Computed Read-Time Review & Lan truyền bắc cầu (`EvaluateReview`, `RelationService.cs#L1041-L1210`):**
   - **Không lưu cứng cờ stale vào file `rel-...`:** Thay vào đó, mỗi lần đọc relation, `EvaluateReview` tính toán trực tiếp trên trạng thái sống của `manifest.enc`, source registry, và workspace pins:
     - `PinsRevision` (`Relations.cs#L899-L904`): Với quan hệ chứng cứ (`DerivedFrom`, `Supports`, `Supersedes`, `AppliesTo`, `Addresses`), nếu `EvidenceSide` đổi revision hoặc nguồn gốc chuyển sang `Unavailable` / mất tích → gắn bitmask `[Flags]` `RelationReviewReason` (`EndpointMissing`, `EndpointRevisionChanged`, `SourceUnavailable`). Riêng `RelatedTo` và legacy managed `Contradicts` không pin revision (`EvidenceSide = None`). (Trên Workspace D107, `PinsWorkspaceRevision` pin **cả 2 đầu** kể cả `Contradicts`, `#L911-L917`).
     - **Lan truyền bắc cầu (`#L1157-L1196`):** Nếu `A` cần xem lại và `B` dựa trên `A` (qua `DerivedFrom` / `Supports`...), dùng BFS (`Queue<StoredRelation>`) gắn thêm cờ `DependencyNeedsReview` cho cạnh dẫn tới `B`, có chặn trần `MaximumPropagationSteps = 4096` (`#L60`).
4. **Non-Disclosing Read (`RelationService.cs#L184-L231`):**
   - Nếu caller là Agent: bắt buộc không chứa workspace endpoint (`#L226`), và `endpointAuthorizer` phải cho phép đọc **cả hai đầu `From` và `To`** đúng revision đã pin (`#L227-L228`). Thiếu quyền hoặc lỗi đều trả chung `RelationReadResult(null, null)` để không biến API đọc relation thành kênh dò xem ngoài zone có file gì.

### 3. Design Patterns & C# Idioms
- **`[Flags] enum` (Bitmask Flags):** `RelationReviewReason` (`1, 2, 4, 8`) dùng phép bitwise `|` (`direct |= RelationReviewReason.EndpointMissing`) để gộp nhiều lý do stale trên một giá trị duy nhất (giống `EnumSet` trong Java hoặc `enum.IntFlag` trong Python).
- **Computed Read-Time Projection (No Stale Flag Sync):** Không lưu cứng `NeedsReview` xuống hàng nghìn file `rel-...` mỗi khi một tài liệu gốc sửa lên revision mới — tính động lúc đọc để tránh đồng bộ kép và sai lệch cache.
- **Two-Layer Identity (`CycleIdentityOf` vs `WorkspacePin`):** Tách định danh nút đồ thị (chống cycle trên ID logic) khỏi selector revision/byte-digest (phát hiện `NeedsReview`).
- **Local Function (`SourceAvailability? AvailabilityOf(...)`, `#L1054-L1088`):** Trong C#, có thể khai báo hàm lồng bên trong một method (`EvaluateReview`) và dùng biến cục bộ của method cha (`availabilityCache`) làm memoization cache gọn nhẹ mà không làm rác phạm vi class.
