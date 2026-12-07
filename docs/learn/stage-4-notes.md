# Stage 4 — Tìm kiếm lai: chữ, nghĩa, bằng chứng `[x]` detailed

> **Câu chuyện business:** Vault đầy chữ, bạn cần hỏi “đâu nói về X?”. Có 2 cách tìm: **tìm chữ** (khớp đúng từ — chính xác nhưng cứng) và **tìm nghĩa** (gần nghĩa — mềm nhưng dễ “tưởng bở”). Stage 4 cho cả hai chạy song song rồi xếp hạng chung: chữ khớp luôn đứng trước nghĩa gần; cái nào cũng phải là bản mới nhất; thiếu là báo thiếu. Toàn bộ chỉ mục là bản suy ra — mất thì làm lại từ gốc, không bao giờ thành “sự thật thứ hai”.

---

## Flow 4.1 — Chỉ mục là bản suy ra, mất thì làm lại `[x]` detailed

**Entrypoints:** `IPrivateIndexStore` / `EncryptedPrivateIndexStore` → `PrivateIndexService` (đánh giá tươi/cũ, dựng lại).

### 1. Vì sao chỉ mục không được thành “sự thật thứ hai”?

- Hồ sơ mã hóa trong vault (canonical) là sự thật duy nhất. Chỉ mục tìm kiếm chỉ là bản phục vụ tra cứu: biết chữ nào nằm ở hồ sơ nào, bản số mấy, ở đâu trong file. Mất file chỉ mục → dựng lại từ hồ sơ, không mất gì.
- Vì thế chỉ mục **không bao giờ ghi ngược** vào hồ sơ, không giữ nội dung đầy đủ kiểu thay thế hồ sơ, không giữ quyền chia sẻ. Mở khóa mới đọc được; khóa là quên sạch.

### 2. Mã hóa toàn phần, chìa mượn theo lần mở khóa

- File chỉ mục, file đang dựng dở, hay file ghi dở do sập nguồn — tất cả đều là ciphertext hoặc không có gì: không có đường nào trên đĩa ở dạng chữ thường (không plaintext, không file tạm, không nhật ký viết trước). (mã: `EncryptedPrivateIndexStore.cs:9-33`)
- Chìa mã hóa không lưu riêng: mượn từ chìa vault mỗi lần mở khóa, xong việc là xóa. Khóa vault là không còn cách nào tạo ra chìa — chỉ mục thành cục sắt vụn cho tới lần mở sau. (mã: `IPrivateIndexKeyProvider` — có chìa hoặc null khi khóa, `PrivateIndex.cs:258-265`; `Reset` vứt thư mục + cache + handle file, `EncryptedPrivateIndexStore.cs:30-33`)

### 3. Mỗi thế hệ gắn dấu vân tay của gốc, bản mới đọc được bản cũ thì chịu thua

- Mỗi lần dựng chỉ mục, thế hệ mới mang dấu vân tay của đúng tập hồ sơ đã dựng từ nó (tên + số bản từng hồ sơ, sắp xếp cố định rồi băm). Đọc thế hệ nào là biết nó dựng từ tập gốc nào — không lẫn đời. (mã: `BeginBulkWrite(canonicalDigest)`, `PrivateIndex.cs:369-387`; băm tập canonical, `PrivateIndexService.cs:763-829`)
- Bản build mới không đọc chỉ mục của bản build mới hơn — từ chối thẳng, chủ dựng lại từ gốc là xong. Không cố “đoán” định dạng mới. (mã: `CurrentVersion`, đời lạ fail closed, `PrivateIndex.cs:92-96`)
- Không có sửa từng dòng: thêm/sửa/xóa một hồ sơ cũng dựng lại cả thế hệ — vì đọc cả thế hệ cũ rồi viết lại cũng tốn chừng ấy, mà còn chắc chắn không sót. (mã: `PrivateIndexService.cs:282-291`)

---

## Flow 4.2 — Ở vừa trong RAM: danh bạ có trần, đọc đúng thứ cần `[x]` detailed

### 1. Ba thứ nằm trong RAM, mỗi thứ một trần

- **Danh bạ thường trú** (hồ sơ nào, bản mấy, nằm ở đâu trong file): thứ duy nhất to dần theo vault — có ngân sách byte riêng; thế hệ nào danh bạ vượt trần thì **từ chối nạp**, không cố nuốt. (mã: `ResidentDirectoryBytes`, `EncryptedPrivateIndexStore.cs:120-136`)
- **Kho bản giải mã**: trần 16MB, dùng ít nhất thì đuổi trước (LRU). Truy vấn xong là kho chỉ giữ đúng thứ vừa chạm, không phình. (mã: `DefaultCacheBudgetBytes`, `RecordCache`)
- **Bảng cộng điểm theo truy vấn**: chạy dưới một khóa, chạm ô nào thì dọn đúng ô đó sau truy vấn — không rò rỉ điểm từ câu hỏi này sang câu hỏi khác. (mã: `_touchedFlags`/`_touched`, `:83-87`)

### 2. Đừng nạp cả kho postings vào RAM

- Danh sách “từ này ở đâu” (postings) không bao giờ nạp hết: hỏi từ nào thì đọc đúng danh sách của từ đó, duyệt ứng viên theo từng đợt có trần (stream batches), tính điểm theo đợt. Hỏi ít từ thì đọc ít. (mã: `StreamSearchCandidates`, `PrivateIndex.cs:339-367` — stream có trần kích thước nhưng không trần bao phủ: mọi ứng viên trong phạm vi duyệt đều được thăm, không bỏ sót để tiết kiệm)
- Phạm vi duyệt do người gọi duyệt (scope đã được chủ duyệt) — hồ sơ ngoài phạm vi không bao giờ rời khỏi máy tìm kiếm, kể cả khi nó khớp từ. (mã: engine tự áp scope, `:342-344`)

---

## Flow 4.3 — Chống tráo bên trong file chỉ mục `[x]` detailed

### 1. Mỗi mẩu tin niêm kèm “lý lịch” của chính nó

- Mỗi bản ghi trong file chỉ mục được niêm bằng AEAD, kèm dữ liệu xác thực (AAD) gồm: mã file (16 byte) + loại bản ghi (1 byte) + vị trí (8 byte) + độ dài (4 byte). Kẻ xấu copy bản ghi từ file A sang file B, hay đè bản ghi này lên chỗ bản ghi khác → kiểm tra niêm rớt ngay. (mã: `AssociatedDataBytes = 16 + 1 + 8 + 4`, `EncryptedPrivateIndexStore.cs:50`; mỗi lần đọc truyền `fileId` + `RecordKind` + offset, ví dụ `:930-951`)
- Mục lục cả thế hệ cũng niêm trong phong bì kín: mở chỉ mục là xác thực cả thế hệ trước, rồi mới cho sờ vào bytes giải mã nào. (mã: đọc + xác thực directory frame `:269-315`; trước khi lộ bản giải mã nào phải qua `ScanGeneration`, `:408-433`)

---

## Flow 4.4 — Cũ là báo cũ, dựng lại mới được tìm `[x]` detailed

### 1. Dấu vân tay gốc đổi là chỉ mục thành cũ

- Mỗi lần hỏi trạng thái, máy lấy dấu vân tay tập hồ sơ đang sống (tên + số bản, đọc từ mục lục mã hóa nên rẻ) so với dấu thế hệ chỉ mục đang giữ. Lệch → đánh dấu cũ (stale). (mã: `PrivateIndexService.Evaluate` băm manifest descriptors, `:354-357`)
- Tìm kiếm trên chỉ mục cũ bị **từ chối** (`search_index_stale`): chỉ chủ vault ra lệnh dựng lại mới được tìm tiếp. Không tìm bừa trên bản đồ cũ rồi trả lời như đúng rồi.
- Dựng dở thì không công bố: cả thế hệ dựng trong một phạm vi ghi, xong mới xuất bản — không bao giờ công bố nửa thế hệ. (mã: `BeginBulkWrite`/`Commit`/`Rollback`, `PrivateIndex.cs:369-417`)

---

## Flow 4.5 — Tìm lai: chữ khớp đứng trước nghĩa gần `[x]` detailed

**Entrypoints:** `WorkspaceHybridSearchService.Search` → `WorkspaceHybridSearchPolicy` → `EncryptedWorkspacePassageIndex` + model E5 ghim.

### 1. Hai kênh, mỗi kênh một việc

- **Kênh chữ (literal):** khớp tên file, đường dẫn, tiêu đề, nội dung — trúng là trúng, chữ nào ra chữ đó.
- **Kênh nghĩa (semantic):** đoạn văn được mã thành vector 384 chiều bằng model E5 **ghim đúng bản** (đúng mã commit model, đúng kích thước + dấu vân tay file model và tokenizer, đúng đồ thị mạng). Thư mục model là lối tắt → từ chối; file model lệch một byte → từ chối; tải lỗi thì dọn sạch rồi báo. Không bao giờ “model nào cũng được”. (mã: `PinnedE5WorkspacePassageEmbeddingModel.cs` — `PinnedRevision`, `OnnxModelBytes`/`Sha256`, `RequirePinnedFile`, `ValidateGraph`)
- Hỏi đúng chữ nguyên văn (cụm trong ngoặc) → kênh nghĩa **tự rút lui** thay vì đưa ứng viên gần đúng: câu hỏi trích dẫn thì không cần “na ná”. Hỏi vào vùng không có nghĩa (trường metadata) hoặc phạm vi rỗng → kênh nghĩa báo rõ lý do không tham gia; lý do luôn đi kèm đáp án, không để người gọi đoán. (mã: `AbstainedExactQuery`, `NotApplicable*`, `WorkspaceHybridSearch.cs:65-78`; `:336-354`)

### 2. Luật xếp hạng chung (ai cũng phải theo)

1. **Chữ khớp đứng trước mọi nghĩa gần** — kể cả nghĩa gần của nội dung mới nhất. Ký hiệu, ngày tháng, câu trích đúng chữ không bao giờ bị đoạn “na ná” đẩy xuống.
2. Trong cùng một hạng, **bản mới đứng trước bản cũ** — bản lưu trữ dù khớp đúng chữ vẫn là hạng dưới của chữ khớp ở bản mới, nhưng vẫn đứng trên mọi nghĩa gần.
3. Rồi mới tới điểm chữ, độ gần nghĩa, giảm dần.
4. Hòa hết thì so đường dẫn → mã file → vị trí → độ dài → trường → số thứ tự chunk, toàn so ordinal — cùng bằng chứng luôn ra cùng thứ tự, chạy lại không xáo. (mã: `WorkspaceHybridSearchPolicy`, `WorkspaceHybridSearch.cs:112-128`)

### 3. Gộp kênh, không trùng, không mất ai

- Cùng một đoạn trúng cả chữ lẫn nghĩa → gộp thành một, mang cả hai tên kênh. Đoạn nghĩa nằm trong đoạn chữ đã trúng → gộp vào đoạn chữ. (mã: `RankAndDeduplicate`, `:242-322`)
- Câu bằng chứng chỉ dựng cho trang trả về — ứng viên trong phạm vi không bao giờ bị vứt để “tiết kiệm chỗ”. (mã: `:80-86`)

---

## Flow 4.6 — Bằng chứng 2 nhịp và lối đi quan hệ `[x]` detailed

### 1. Nhịp 1: trúng trực tiếp. Nhịp 2: họ hàng của cái trúng

- Đáp án gồm ứng viên trúng trực tiếp (chữ = hạng 0, nghĩa = hạng 2) **và** hồ sơ liên quan tới chúng qua quan hệ (hạng 1 ở giữa): ủng hộ/liên quan đi kèm, mâu thuẫn gắn nhãn “bằng chứng ngược” riêng. Mỗi lối đi ghi rõ đã qua những quan hệ gì (`relation_supports`, `relation_derived_from`...). (mã: `BuildRankedEvidence`, `WorkspaceHybridSearchService.cs:868-934`)
- Lối đi quan hệ tối đa 2 bước (Stage 2 cho DAG dài, tìm kiếm chỉ cần gần): đủ để thấy “kết luận này dựa vào đâu”, không lan man cả đồ thị. (mã: `MaximumRelationHops = 2`, `:214`; BFS `:631-697`)
- Bản cũ trong đáp án giữ nguyên cờ “cũ” kèm lý do — cũ mà khớp đúng chữ vẫn có giá trị đối chiếu, nhưng ai cũng thấy nó là cũ. (mã: `Stale` + `SelectionReasons`, `:1138-1141`)

---

## Flow 4.7 — Cổng recall: ghim, hạ bậc, cất kho `[x]` detailed

### 1. Tìm xong còn phải qua cổng của chủ

- Mọi ứng viên trước khi trả đều đi qua bộ nhớ “chủ đã dặn gì về hồ sơ này”: ghim (ưu tiên), hạ bậc (xếp dưới), cất kho (ẩn khỏi gợi ý mặc định — muốn xem phải xin rõ). Cất kho không phải xóa: gọi đúng ID vẫn đọc được. (mã: `FilterRecallCandidates`, `:397-403`; chính sách ở `recall-policy.enc`, Stage 2 mục Flow 2.3)
- Tìm theo mục đích (agent recall): phạm vi là tập file đã ghim đúng bản; chỉ mục lệch bản là từ chối cả lượt (`scope_stale`); kênh nghĩa không chạy được mà câu hỏi không phải trích dẫn đúng chữ thì từ chối — không trả lời nửa vời. (mã: `:276-310`, `:322-328`, `:383-386`)
- Đọc tới đâu kiểm tới đó: cây workspace đổi giữa chừng → hủy (`snapshot_changed`); nhãn gắn trên đoạn đổi bản giữa chừng → báo đụng. (mã: `:405-420`)

---

## Flow 4.8 — Gói ngữ cảnh: ghim gì đọc nấy, thiếu báo thiếu `[x]` detailed

**Entrypoints:** `WorkspaceContextPackService.ResolvePreview` / `Read`.

### 1. Chủ ghim đúng đoạn, máy đọc đúng đoạn

- Bạn ghim file + đoạn (vị trí, độ dài, dấu vân tay) — máy đọc đúng bản đã đóng băng, băm lại đoạn đó đối chiếu dấu vân tay, lệch là từ chối cả gói (`scope_selection_unavailable`). Không đoán, không lấy gần đúng. (mã: `WorkspaceContextPackService.cs:105-128`)
- Ngân sách 64KB cho cả gói: quá thì báo thiếu chỗ, không tự cắt bớt trong im lặng. Chỗ nào không lấy được thì ghi “giấy báo thiếu” (trích dẫn + lý do) thay vì bịa chữ lấp vào. (mã: `MaximumBudgetBytes`, `WorkspaceContextPackGap`)
- Kèm xem trước quan hệ của file ghim — biết nó liên quan tới ai trước khi mang đi dùng.

---

## Mẫu thiết kế dùng lại được (tên pattern chỉ để tra cứu)

- **Bản suy ra, làm lại được (rebuildable derivative):** gốc là sự thật duy nhất; bản phục vụ tra cứu mất thì dựng lại, cũ thì báo cũ.
- **Niêm từng mẩu + AAD lý lịch:** copy/đè bản ghi là rớt niêm ngay.
- **Trần RAM 3 lớp (danh bạ + kho giải mã + bảng điểm):** vượt trần thì từ chối hoặc stream theo đợt, không nuốt cả kho.
- **Chữ trước nghĩa, mới trước cũ, hòa thì ordinal:** thứ tự chạy lại không xáo.
- **Kênh nghĩa biết rút lui:** trích dẫn đúng chữ thì semantic abstain; luôn báo lý do tham gia/không tham gia.
- **Ghim gì đọc nấy + giấy báo thiếu:** đối chiếu digest từng đoạn, thiếu thì ghi gap, không bịa.
