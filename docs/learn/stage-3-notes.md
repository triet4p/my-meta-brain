# Stage 3 — Ingestion, Workspace & DocumentBridge (chi tiết)

> **Trạng thái:** cả 7 flow đã trace chi tiết từ code, viết business trước — mã chỉ là chú thích tra cứu cuối câu.

---

## Flow 3.1 — Đăng ký nguồn (enrollment) & Ranh giới folder `[x]` detailed

> **Câu chuyện business:** Bạn có một thư mục ghi chép, ví dụ `D:\ghi-chep\`. Bạn muốn Meta Brain “nhớ hộ” những gì trong đó, nhưng **không muốn nó tự ý lục cả ổ đĩa** — nó chỉ được đụng đúng chỗ bạn chỉ định. Flow này là buổi “giới thiệu và ký tên” giữa bạn và vault. Nhớ 3 chữ: **preview là *nhìn*, enroll là *nhận quen*, refresh là *hỏi thăm thường xuyên*** (refresh thuộc Flow 3.2).

### 1. Enroll nghĩa là gì? (3 ý, không code)

- **Ý 1 — Chỉ mặt đặt tên:** bạn chỉ vào file/thư mục và nói “đây là nguồn tin của tôi, thuộc vùng riêng tư”. Trước đó vault coi nó là người lạ, không bao giờ tự mở.
- **Ý 2 — Chụp dấu vân tay:** ngay lúc giới thiệu, vault ghi nhớ “hình dáng” hiện tại của từng file (dài bao nhiêu, nội dung ra sao). Về sau mỗi lần đọc lại, nó đối chiếu với dấu vân tay này — file bị ai tráo đổi ngoài ý bạn thì nó từ chối, không ăn bừa.
- **Ý 3 — Ký tên nhưng chưa trao chìa khóa đọc hàng ngày:** ký xong không có nghĩa vault tự vào đọc mỗi giờ. Muốn tự cập nhật định kỳ, bạn phải gật đầu thêm một lần nữa (refresh opt-in, Flow 3.2).

### 2. Hai đường đăng ký: một cuốn sổ vs cả kệ sách

- **Một file lẻ:** đơn giản — kiểm tra đường dẫn viết có hợp lệ không, đọc thử một bản sao giới hạn dung lượng, chụp dấu vân tay, ghi tên vào sổ đăng ký. Đọc không được (thiếu file, quá lớn, không đọc nổi) thì báo lỗi đúng tên, chưa ghi gì cả. (mã: `Enroll`, `SourceIngestionCoordinator.cs:167-208`)
- **Cả thư mục:** rủi ro hơn nhiều — bạn không biết trong đó có gì, có thể có lối tắt dẫn ra ngoài. Nên phải qua 3 bước: xem thử → ký xác nhận → ghi sổ có bảo hiểm. Chi tiết dưới đây.

### 3. Bước 1 — Xem thử (preview): chỉ nhìn, không sờ

1. Chỉ chủ vault được xem, AI/agent không có cửa. (mã: kiểm tra `PrincipalKind.Owner`, `SourceIngestionCoordinator.cs:223-226`)
2. Lựa chọn của bạn (thư mục nào, lấy file kiểu gì, bỏ file kiểu gì, giữ bản thô tới khi nào) được chuẩn hóa trước — viết sai báo ngay, chưa chạm gì tới đĩa.
3. **Kiểm tra sức khỏe sổ sách trước khi cho xem:** nếu danh sách đăng ký cũ đã hỏng thì từ chối luôn, không cho xem preview trên nền hỏng. (mã: `_enrollments.List`, `SourceIngestionCoordinator.cs:235`)
4. Đi liệt kê tên file và đánh dấu “lấy / bỏ”, **không mở nội dung bất kỳ file nào**.
5. Tờ preview chỉ nằm **trong RAM**, có hạn dùng và có trần số lượng chống spam — hết hạn là phải xem lại từ đầu. (mã: `_folderPreviews`, `FolderPreviewLifetime`, `MaximumPendingFolderPreviews`)

### 4. Bước 2 — Đi liệt kê mà không bị dụ ra ngoài

Kẻ xấu có thể đặt “cửa hậu” trong thư mục: một lối tắt (symlink/junction) trỏ từ `D:\ghi-chep\` sang `C:\Windows`. Nếu vault đi theo, nó sẽ đọc trộm ngoài vùng bạn duyệt. Cách chống có 3 lớp (mã: `SourceFolderFileEnumerator.cs`):

1. **Kiểm tra cả con đường dẫn tới thư mục:** đi từ gốc ổ đĩa xuống từng chặng, chặng nào là lối tắt thì từ chối cả thư mục (`source_folder_reparse_point`). Không chỉ nhìn thư mục bạn chỉ, mà nhìn cả đường đi tới nó. (mã: `GetRootAttributesWithoutReparseAncestors`, `:193-229`)
2. **Gặp lối tắt thì ghi tên rồi bỏ qua, không bao giờ đi vào:** duyệt bằng danh sách chờ thay vì đệ quy; mỗi thư mục khi tới lượt đều kiểm tra lại từ đầu (kẻ xấu gắn lối tắt vào giữa chừng vẫn bị bắt). Thư mục con là lối tắt → ghi một dòng “bỏ qua vì là lối tắt”, đi tiếp chỗ khác. (mã: `:41-141`, lý do `excluded_reparse_point`)
3. **Mọi đường đi đều phải nằm trong nhà:** mỗi file tìm thấy đều được tính đường tuyệt đối rồi đối chiếu có nằm dưới thư mục gốc không — lọt ra ngoài là từ chối (`source_folder_outside_root`), kể cả khi lối tắt qua mặt được lớp 2. (mã: `:87-91`)
4. **Lấy đúng file bạn gọi tên:** bạn bắt buộc phải khai mẫu file muốn lấy (ví dụ `*.md`); file không khớp bị gắn lý do “không nằm trong mẫu” nhưng vẫn liệt kê cho bạn thấy. (mã: `NormalizePatterns`, `:122-133`)
5. **Không tin nửa vời:** liệt kê quá đông thì dừng (`source_folder_limit`); đang liệt kê mà thư mục đổi/thu hồi quyền thì bỏ hết, báo “thư mục đã đổi” thay vì giao nửa danh sách. Xong thì sắp xếp theo thứ tự cố định để bước sau so sánh được từng byte. (mã: `:82-85`, `:136-149`)

### 5. Bước 3 — Ký tên xác nhận: kiểm lại rồi mới ghi sổ

1. **Cửa ký tên kép:** bạn phải gõ đúng chữ `ENROLL` **và** đưa đúng mã tờ preview còn hạn. Tờ preview **dùng một lần** — ký xong là hủy, đưa lại tờ cũ là hết hiệu lực. (mã: `EnrollFolder`, `SourceIngestionCoordinator.cs:280-294`, lỗi `source_folder_preview_expired`)
2. **Liệt kê lại từ đầu rồi đối chiếu:** vault đi liệt kê thư mục lần nữa và so từng dòng với tờ preview (kể cả lý do bỏ qua). Ai thêm/bớt/đổi file trong lúc bạn đọc preview → hủy (`source_folder_preview_stale`), làm lại. (mã: `:301-317`)
3. **Tên thành viên cố định:** mỗi file có tên định danh suy ra từ vị trí tương đối trong thư mục — đăng ký lại cùng thư mục không sinh tên mới, không rác. (mã: `MemberSourceIdFor`, `:324-328`)
4. **Đăng ký lại thì nhận ra, đổi ý thì báo rõ:** thư mục đã đăng ký rồi mà lựa chọn và danh sách y hệt → trả lời “đã đăng ký rồi”, không ghi lại. Đổi lựa chọn → báo `source_folder_conflict`; đổi danh sách file → báo `source_folder_membership_changed` (không tự gộp). File nào đã bị xóa vĩnh viễn thì cấm đăng ký lại. (mã: `:329-370`)
5. **Chụp dấu vân tay từng file:** đọc bản sao giới hạn từng file, lưu bộ thông tin (tên, vị trí, đường dẫn, độ dài + dấu vân tay), rồi **xóa bản sao khỏi RAM ngay**. (mã: `:372-403`, `ZeroMemory`)
6. **Ghi sổ có bảo hiểm 2 lớp:** file nào đã có hồ sơ thì mở ra đối chiếu (tên/đường dẫn/vùng phải khớp, lệch là báo `source_folder_registry_conflict`). File mới thì **ghi vào sổ nợ trước** (journal liệt kê các ID sắp tạo), rồi mới tạo hồ sơ từng cái. Lỗi giữa chừng → xóa ngược từ cuối lên những hồ sơ vừa tạo; xóa cũng lỗi → đánh dấu “còn nợ dở” để lần sau biết đường dọn. Kèm một “tờ ủy nhiệm rollback” để bước lưu danh sách thành viên sau đó thất bại thì vẫn dọn được. (mã: `RegisterFolderSources`, `:410-556`, `BeginFolderRegistrationRecovery`, `RollbackFolderSourceRegistrations`)

### 6. Đổi chỗ & thu hồi: chuyển nhà và cắt lịch thăm

- **Đổi chỗ (relocate):** ví dụ bạn di chuyển file sang ổ mới. Vault tìm hồ sơ cũ, từ chối nếu nguồn đã bị thu hồi/cách ly; số phiên bản bạn đưa phải khớp (chống hai người đổi cùng lúc). Rồi đọc file ở chỗ mới và **đối chiếu dấu vân tay với hồ sơ cũ** — khác một byte là từ chối. Hiểu nôm na: chuyển nhà được, nhưng đồ đạc phải còn nguyên. (mã: `Relocate`, `SourceIngestionCoordinator.cs:589-643`, lỗi `source_relocation_changed`)
- **Thu hồi (revoke):** chỉ chủ vault được thu hồi. Việc đầu tiên là **báo dừng mọi lịch đọc** của nguồn đó, rồi mới đóng dấu thu hồi — để lịch đọc đang chạy dở cũng phải dừng, không đọc lén thêm lần nào. (mã: `Revoke`, `:646-655`, `RequestSourceRefreshStop`)

### 7. Mẫu thiết kế dùng lại được (tên pattern chỉ để tra cứu)

- **Chuẩn hóa ở cửa trước khi chạm đĩa:** mọi đường dẫn/mẫu file được gọt giũa đúng chuẩn trước — lỗi gõ sai không bao giờ biến thành lỗi đĩa khó hiểu.
- **Xem thử rồi kiểm lại (preview-then-confirm):** không tin tờ preview cũ, liệt kê lại và so từng dòng — cùng họ với nguyên tắc “kiểm tra 2 lần” ở Stage 1 (cho đọc → giải mã → kiểm lại quyền).
- **Cam kết bằng dấu vân tay thay vì tin đường dẫn:** tin nội dung (độ dài + digest) chứ không tin cái tên file — cùng họ với kiểm tra phiên bản (`expectedRevision`) ở Stage 2 nhưng áp cho file ngoài vault.
- **Sổ nợ + tờ ủy nhiệm rollback:** không có ngân hàng dữ liệu (database) hỗ trợ transaction thì tự viết sổ tay: ghi nợ trước, làm sau, hỏng thì xóa ngược.
- **Vé dùng một lần, có hạn, có trần:** mã preview hết hạn/dùng một lần/giới hạn số lượng — chống dùng lại vé cũ và chống spam.

## Flow 3.2 — Hỏi thăm định kỳ (refresh) & bốn mặt trạng thái `[x]` detailed

> **Câu chuyện business:** Đăng ký (3.1) xong, bạn muốn vault tự ghé đọc mỗi ngày (nền) hoặc bạn bấm đọc ngay (tay). Cả hai dùng chung một “lịch trình” — và bất kỳ lúc nào bạn bảo dừng (tạm nghỉ, thu hồi, rút đồng ý, khóa vault) thì lịch phải dừng đúng ranh giới: không đọc lén thêm lần nào, không mất dấu đã đọc tới đâu.

### 1. Bốn mặt trạng thái độc lập (vì sao không gộp thành một nhãn?)

- Một nguồn luôn có 4 câu hỏi riêng, đừng trộn làm một:

    - **Còn gặp được không** (availability): file còn đó không, mở đọc được không?
    - **Còn giữ nguyên bytes không** (preservation): bản thô mã hóa đang giữ tới khi nào?
    - **Hiểu tới đâu** (interpretation): đã diễn giải tới vị trí nào; gặp bản ghi lạ thì cắm cọc dừng (barrier), phần đuôi giữ lại chứ không đoán mò.
    - **Đã rút ra được gì** (derivation): những sự kiện đã ghi vào nhật ký.
- Mỗi mặt có đời riêng: file mất không có nghĩa hồ sơ sai; chưa hiểu không có nghĩa bytes mất. Trong mã, cuốn nhật ký mỗi nguồn mang cả 4 thứ này cùng lúc (mã: `SourceIngestionJournal` — events + diagnostics + `PreservedRecords` + `VersionBarrierOffset`, `SourceIngestionCoordinator.cs:1231-1251`).

### 2. Một lịch chung cho đọc tay và đọc nền

- Bạn bấm đọc hay vault tự đọc nền đều đi qua cùng một lượt `Refresh` — không hai đường riêng, không hai luật riêng. (mã: `Refresh`, `SourceIngestionCoordinator.cs:1562`)
- **Chống giành nhau bằng cổng nhường:** lượt đọc của bạn được ưu tiên; vòng nền thấy bạn đang bận thì lùi lại, làm xong mỗi lát việc lại nhường cổng cho bạn. Cổng này chỉ là chốt “ai đi trước”, không giữ key/nội dung/dấu đọc nên khóa hay khởi động lại không đổi nghĩa. (mã: `BackgroundRefreshGate.cs` — `TryEnter`/`WaitAsync`, vòng nền lùi khi cổng bận)
- **Ai tới trước thắng, kẻ tới sau báo đụng:** nhật ký ghi theo đúng phiên bản đã cam kết lúc enroll; hai lượt cùng ghi một phiên bản thì lượt thua báo `journal_conflict` chứ không đè lên nhau. (mã: ghi journal kèm revision đang sống, `SourceIngestionCoordinator.cs:1254-1268`)

### 3. Ai cũng có quyền phủ quyết, dừng đúng ranh giới

Mỗi nguồn trước khi đọc phải đi qua hàng rào kiểm tra theo thứ tự — rớt ở đâu thì ghi đúng lý do ở đó, dấu đọc đứng yên, không mở file: (mã: `SourceIngestionCoordinator.cs:1603-1679`)

1. Đã thu hồi → `skipped_revoked`; đang tạm nghỉ → `skipped_paused`; đang cách ly → `skipped_quarantined`.
2. Chủ đã rút đồng ý đọc riêng nguồn này → `skipped_source_opted_out`; có lệnh dừng khẩn → `skipped_source_stop_requested`.
3. Nguồn thuộc folder mà folder chưa đồng ý đọc → `skipped_folder_opted_out`; folder đang bị yêu cầu dừng → `skipped_folder_stop_requested`.
4. Nguồn độc lập mà chưa từng đồng ý đọc → `skipped_not_opted_in` — đăng ký (3.1) không bao giờ tự thành đồng ý đọc.
- **Tắt giữa chừng thì dừng gọn:** folder bị rút đồng ý ngay lúc đang liệt kê thành viên, hoặc vault bị khóa ngay lúc đang đọc — việc dở dang bị hủy tại đúng ranh giới, không ghi state nửa vời, dấu đọc đóng băng ở lần ghi chắc chắn cuối cùng. Bộ nhớ đệm xóa sạch, không để lại nửa bộ đệm trên RAM. (mã: bắt `OperationCanceledException` khi token dừng bị hủy, `:1596-1600` và `:1686-1694`; `finally` xóa bytes, `:1288-1301`)
- **Các nút bấm dừng/nghỉ:** tạm nghỉ chỉ đánh dấu (mã: `Pause`, `:1304-1313`); đọc tiếp thì xóa lệnh dừng (mã: `Resume`, `:1315-1323`); rút đồng ý đọc thì báo dừng trước rồi mới ghi (mã: `SetRefreshOptIn`, `:1325-1338`); folder cũng vậy — bật thì tôn trọng danh sách rút cũ, tắt thì báo dừng trước (mã: `SetFolderRefreshOptIn`, `:1347-1373`).

### 4. Thành viên folder: người cũ giữ ghế, người mới phải qua cửa

- **Cả cụm biến mất:** nếu thư mục gốc không còn, mọi thành viên cũ giữ nguyên hồ sơ; lượt đọc chỉ báo từng đường vắng ở bên dưới — không tự xóa đăng ký, không thu hồi hộ. (mã: `RefreshFolderMembership`, `:1757-1761`)
- **Người cũ không xếp hàng lại:** liệt kê thấy file đã là thành viên thì bỏ qua, đọc tiếp như bình thường ở lượt nguồn.
- **Người mới phải qua 4 cửa mới được vào:** (mã: `:1784-1844`)
  1. Nằm trong sổ xóa vĩnh viễn → cấm (`resource_purged`).
  2. Đã rút đồng ý từ đời cũ / có lệnh dừng khẩn → ghi lý do rồi bỏ qua, không đọc.
  3. Đang bị cách ly (chưa rõ vùng/định dạng) → bỏ qua, chờ chủ quyết (chi tiết ở Flow 3.3/3.4).
  4. Đã có hồ sơ cũ mà lệch vùng/đường/định dạng → báo `source_enrollment_conflict`, không tự gộp.
- **Đọc không nổi thì ghi lý do rồi đi tiếp:** file mới mà thiếu/quá lớn/không đọc được thì ghi đúng mã (`source_missing`/`source_too_large`/`source_unreadable`) cho riêng nó, cả folder vẫn đọc tiếp. Đọc được thì chụp dấu vân tay, gom vào đợt thêm thành viên — ghi bằng cùng cơ chế sổ nợ + rollback đã gặp ở 3.1. (mã: `:1858-1926`)
- **Đọc tới đâu, đánh dấu tới đó:** nhật ký lưu vị trí đã đọc xong + dấu vân tay mới; lần sau đọc tiếp từ dấu cũ, không đọc lại từ đầu, không trùng sự kiện. Nhật ký đầy thì báo `journal_limit` và giữ nguyên dấu cũ. (mã: `:1201-1219`, `:1277-1287`)

### 5. Nhật ký chỉ ghi mã lỗi, không chép lời khai

- Gặp bản ghi lạ/không hiểu: chỉ ghi **mã lỗi + vị trí**, tuyệt đối không chép nội dung hội thoại vào nhật ký. (mã: hàm ghi diagnostic trong `Ingest`, `:1012-1026`)
- Đọc lại bản thô đã giữ: chỉ chủ vault, chỉ đúng vị trí đã giữ, hết hạn giữ là từ chối; đọc từ nhật ký mã hóa, không mở lại file gốc. (mã: `ReadPreservedRecord`, `:1386-1425`)
- Nguồn chưa rõ vùng/định dạng: giữ trong khu cách ly, không đọc nội dung, không đoán vùng — chờ chủ quyết định. (mã: `SubmitMappingUnknown`, `:1427-1444`)

### 6. Trạng thái trung thực: thiếu là thiếu, dừng là dừng

- Hỏi thăm trạng thái (`Status`) chỉ sờ vào đúng đường đã đăng ký của nguồn đang hoạt động; nguồn tạm nghỉ/thu hồi/cách ly thì báo đúng đời sống của nó, không đọc, không dò la. (mã: `Status`, `:657-665`)
- File trong folder bị xóa: báo vắng, giữ hồ sơ và lịch sử — mất không đồng nghĩa bị thu hồi, khác hẳn với thu hồi chủ động ở 3.1.

### 7. Mẫu thiết kế dùng lại được (tên pattern chỉ để tra cứu)

- **Một lịch chung cho hai nhịp (tay + nền) + cổng nhường nhau:** thay vì hai đường đọc riêng dễ lệch luật.
- **Phủ quyết nhiều lớp, dừng ở ranh giới, dấu đọc đóng băng:** mọi lệnh dừng đều có hiệu lực trước lần đọc tiếp theo, không bao giờ “đọc nốt lần này đã”.
- **Đọc tiếp từ dấu cũ (offset):** nhật ký lưu vị trí + dấu vân tay, crash hay khóa máy xong đọc tiếp không trùng không sót.
- **Nhật ký chỉ mã lỗi, không transcript:** chẩn đoán mang code + offset, nội dung hội thoại không bao giờ lọt vào log/state.
- **Bốn mặt trạng thái độc lập:** hỏng mặt nào báo mặt đó, không gộp thành một nhãn “tốt/xấu” gây hiểu lầm.

## Flow 3.3 — Đọc phiên chat mà không nhận vơ lời ai `[x]` detailed

> **Câu chuyện business:** Vault đọc file lịch sử chat của Codex/OMP để nhớ hộ bạn. Nguy hiểm: trong file có lời bạn, lời AI, kết quả chạy lệnh, thông báo hệ thống trộn lẫn. Nếu gán nhầm một câu AI nói thành “bạn đã xác nhận”, tri thức trong vault bị đầu độc mà bạn không hay. Nên luật chơi: **chỉ tin lời khai của chính file, không suy đoán**; gặp dòng lạ thì từ chối đúng dòng đó — không bỏ qua im lặng, không đoán mò.

### 1. Luật chơi chung: đọc từng dòng, một dòng một sự kiện

- File là JSONL: mỗi dòng một bản ghi. Dòng cuối chưa đủ (thiếu dấu xuống dòng) thì báo “cần thêm bytes”, không cố đoán nửa dòng. (mã: `NeedMoreBytes` khi chưa thấy newline, `CodexSessionNormalizer.cs:77-87`, `OmpSessionNormalizer.cs:100-109`)
- Mỗi dòng phải là object JSON có trường loại bản ghi + thời gian; thiếu hoặc sai định dạng → từ chối với mã đúng tên (`time_missing`, `json_invalid`, `not_object`...). Dấu vân tay tính trên đúng bytes đã đọc, kể cả ký tự xuống dòng — sau này đối chiếu không cãi được. (mã: Codex `:105-150`, OMP `:124-146`)
- Một dòng chỉ cho ra đúng một sự kiện, mang theo: ai nói, mã sự kiện, dấu vân tay, thời điểm xảy ra.

### 2. Codex: chỉ vai “user” mới là lời bạn

- File Codex gồm các bản ghi dạng `{timestamp, ordinal?, type, payload}` — mọi hình dạng được chấp nhận đều đã quan sát từ phiên thật (người viết: Codex Desktop 0.153.0-alpha.5) và đối chiếu mã nguồn upstream (`RolloutLine`). Loại chưa từng thấy → từ chối, không “chắc bản mới cũng giống”. (mã: tài liệu hỗ trợ, `CodexSessionNormalizer.cs:12-55`)
- **Quy tắc gán tác giả:** chỉ khi file khai vai `user` thì mới là lời bạn. Vai assistant/tool/developer → tác giả tương ứng. Thông báo máy (event_msg) kể cả khi nhắc lại lời bạn cũng chỉ tính là System — vì đó là máy kể lại, không phải bạn nói. (mã: `Message`, `:290-344`)
- Vai lạ → từ chối cả dòng chứ không gán bừa (`role_unsupported`). Thiếu trường bắt buộc (định danh cuộc gọi tool, kết quả tool...) → từ chối: thiếu bằng chứng khai thì không phải bản ghi để hiểu. (mã: `Requires`, `:413-431`)

### 3. OMP: vai + lời khai kép, chuỗi cha-con

- Mỗi bản ghi OMP có `id` + `parentId` tạo thành chuỗi (chỉ gốc mới không có cha). Kiểm tra ngữ pháp chuỗi từng dòng: thiếu/sai định dạng id là từ chối. Nhờ vậy sự kiện nào cũng biết “nút nào sinh ra nó”, giữ nguyên cấu trúc phiên gốc. (mã: `TryReadValidatedChainEnvelope`, `OmpSessionNormalizer.cs:187-212`)
- Tin nhắn vai user **còn phải tự khai thêm** `attribution: "user"` mới được tính là lời bạn; khai khác là từ chối chứ không lưu thành lời bạn. Vai assistant → lời AI; kết quả tool (`toolResult`) → lời tool. Tin nhắn mở rộng (`custom_message`) gán theo đúng trường khai báo (`user`/`agent`), giá trị khác → từ chối. (mã: `:328-371`, `:541-588`)
- Các hồ sơ hệ thống (tiêu đề, session, đổi config, ghim credential, compaction...) luôn là System, không bao giờ thành lời người hay lời AI.
- Đoạn bị tóm tắt (compaction) giữ nguyên biên `firstKeptEntryId` đã kiểm tra — phần đã mất không bịa lại. (mã: tài liệu `:53-55`)

### 4. Gặp phiên bản lạ: cắm cọc, giữ đuôi, ngừng diễn giải

- **Cọc phiên bản:** bản ghi đầu phiên (`session`) khai version khác bản đã biết (OMP: khác 3) → cắm cọc ngay tại đó. (mã: `isVersionBarrier`, `:171-184`)
- **Khi chạm cọc:** ghi mã chẩn đoán đúng vị trí, cắm cọc vào nhật ký, giữ nguyên toàn bộ phần đuôi còn lại vào kho bảo tồn (nếu bạn đã bật giữ bản thô), rồi **DỪNG diễn giải** — không đoán tiếp. (mã: `SourceIngestionCoordinator.cs:1174-1184`)
- **Lần sau gặp lại:** thấy cọc cũ mà file không đổi → báo lại mã cũ, không đọc lại; file dài thêm mà bạn không bật giữ bản thô → cũng dừng. Thà thiếu còn hơn sai. (mã: `:968-992`)
- Kho bảo tồn chỉ ghi khi có thứ cần giữ (bản thô hoặc cọc) — nhật ký không phình vì chuyện không đâu; đọc trong 3.2 mục 5. (mã: journal v2 chỉ tạo khi `preservedRecords`/`versionBarrierOffset` tồn tại, `:1231-1236`)

### 5. Không bỏ qua im lặng, không đoán, không trộn

- Dòng lạ: từ chối đúng vị trí với đúng mã (`type_unsupported`, `item_type_unsupported`...), ghi vào chẩn đoán — ai mở nhật ký cũng thấy đã dừng ở đâu, vì sao.
- Thiếu trường bắt buộc: từ chối — “thiếu bằng chứng khai thì không diễn giải”.
- Không suy “bản mới chắc giống bản cũ”, không gán tác giả từ nội dung câu (thấy chữ “tôi đồng ý” không có nghĩa là bạn nói), không để lời tool lọt thành lời bạn (giữ nguyên tắc Stage 2: tool output không bao giờ thành user statement).

### 6. Mẫu thiết kế dùng lại được (tên pattern chỉ để tra cứu)

- **Chỉ tin lời khai của nguồn (declared attribution):** tác giả lấy từ trường khai báo, không suy từ nội dung hay vai trò lân cận.
- **Một dòng một sự kiện + digest trên bytes gốc:** sự kiện nào cũng truy được về đúng bytes sinh ra nó.
- **Cọc phiên bản:** cắm cọc, giữ đuôi, ngừng diễn giải; gặp lại cọc cũ thì báo mã cũ thay vì đọc lại.
- **Từ chối tường minh đúng vị trí:** mọi thứ không hiểu đều thành diagnostic có offset — không silent drop, không giả valid.

## Flow 3.4 — Ghi lại nguyên văn trước khi hiểu `[x]` detailed

> **Câu chuyện business:** Bạn đọc được một bài viết hay, muốn giữ lại nguyên văn vào vault để sau này suy nghĩ tiếp. Nguy hiểm có 2: (1) nhờ AI tóm tắt trước khi lưu — AI bịa thêm/bớt là mất bản gốc; (2) để app tự đoán tiêu đề/tác giả từ link — đoán sai thành “sự thật”. Nên luật: **lưu nguyên văn trước, hiểu sau**; thiếu thông tin thì để trống, không suy.

### 1. Lưu trước, hiểu sau (vì sao phải qua registry trước mọi việc khác?)

- Khi bạn bấm lưu, vault ghi ngay toàn bộ chữ bạn đưa vào một hồ sơ nguồn mã hóa — xong mới tính chuyện phân loại/tóm tắt/trích xuất (việc đó của Stage khác). Kể cả khi gọi AI tóm tắt thất bại giữa chừng, bản gốc vẫn còn nguyên. (mã: `ResearchCaptureService.Capture`, `ResearchCaptureService.cs:40-93`)
- Đường ghi là đường registry chuẩn (tạo mới + khóa phiên bản, người ghi lấy từ phiên đăng nhập) — không đường tắt, không đặc quyền. Nguồn lưu kiểu này độc lập với tri thức, với quyền chia sẻ, với nhà cung cấp AI: ở đây **không phân loại, không tóm tắt, không trích xuất gì cả**. (mã: ghi qua `SourceRegistryService.Create`, `:87`)
- Link bạn dán kèm chỉ là chuỗi ghi chú “lấy từ đâu”, vault **không bao giờ tự mở link đó ra đọc**. Không cần mạng, không cần nhà cung cấp AI cũng lưu được.

### 2. Chữ phải sạch mới lưu, thiếu thì để trống

- Chữ đưa vào phải là UTF-8 hợp lệ — sai một byte là từ chối kèm giải thích, giữ nguyên trong khung soạn để bạn sửa, không lưu nửa vời. Đọc lại sau khởi động/khóa-mở phải trả đúng từng ký tự. (mã: `StrictUtf8` ném `DecoderFallbackException` → `ArgumentException`, `:29-67`)
- Ngày nguồn (nếu có) phải là giờ UTC chuẩn; các trường tùy chọn (tiêu đề, link, tác giả, ngày) thiếu thì giữ “không biết” — **không suy từ link, không suy tiêu đề từ nội dung, không suy tác giả từ tên miền**. Thiếu vẫn là thiếu. (mã: `:69-72`, `Version: null`, author/text giữ nguyên khai báo)
- Bản ghi này là “nguồn”, không phải “niềm tin của bạn” — lưu xong không ai được dán nhãn nó thành “bạn đã xác nhận” (giữ nguyên tắc Stage 2).

### 3. Khóa là khóa, kênh nào việc nấy

- Vault đang khóa mà gọi lưu → báo `vault_locked`, không ghi nháp plaintext ra đĩa, không báo “đã lưu” giả.
- Kênh trao đổi metadata (danh sách, trạng thái) không mang theo nội dung chữ — chữ chỉ đi qua đường đọc đúng phiên bản của chủ vault. (mã: `Read` qua `SourceRegistryService.Read`, `:102-111`; metadata không có text)

### 4. Mẫu thiết kế dùng lại được (tên pattern chỉ để tra cứu)

- **Nguyên văn trước, cấu trúc sau (verbatim-first):** bản thô bất biến là sự thật duy nhất; mọi diễn giải sau này sai thì làm lại từ bản thô.
- **Từ chối thay vì đoán:** thiếu trường thì null/unknown, sai encoding thì từ chối — không “thông minh” hộ người dùng.
- **Không fetch URL:** link là chuỗi ghi chú, không phải lệnh đi đọc.

## Flow 3.5 — Bàn làm việc mã hóa: file, trích dẫn, thùng rác `[x]` detailed

> **Câu chuyện business:** Ngoài nguồn đọc từ ngoài vào (3.1–3.4), bạn cần một “bàn làm việc” ngay trong vault: soạn file, sửa nhiều bản, trích dẫn một đoạn để gắn nhãn (3.6), xóa nhầm thì nhặt lại, xóa thật thì mất hẳn. Mọi thứ mã hóa, mọi lần sửa đều đánh số, trích dẫn cũ không bao giờ bị lén trỏ sang nội dung mới.

### 1. Mở bàn: có chìa mới vào, mở sai không nửa vời

- Mở workspace cần đúng mã vault + đúng chìa dữ liệu; cây thư mục rỗng bắt đầu từ bản số 1 đã chốt — hành động đầu tiên bị từ chối thì không để lại gì dang dở, sự cố giữa chừng cũng chỉ để lại thế hệ mồ côi chứ không bao giờ mất con trỏ đã chốt. (mã: `Open`, `Initialize`, `CreateEmptyState`, `EncryptedWorkspaceStore.cs:247-333`)
- Tạo file/thư mục mới đều kiểm tra 2 lần: kiểm trước cho bạn xem, và kiểm lại ngay trước lúc ghi — luật giữ tới tận điểm chốt. (mã: `ValidateNewNode` + `CreateFolder`/`CreateFile`, `:340-393`)

### 2. Sửa file: thêm bản mới, giữ bản cũ, trích dẫn cũ đánh dấu hết hạn

- Sửa là **thay đúng nội dung file đang chọn**: bytes mới thành bản tiếp theo của cùng một file (định danh, tên, chỗ đứng, quan hệ giữ nguyên), bản cũ vẫn đọc được, không xóa ở đây. Sửa sai số bản đang có → từ chối (chống hai người sửa đè nhau). (mã: `ReviseFile`, `:405-444`, `expectedContentRevision` sai → `Conflict`)
- Mỗi file có trần số bản giữ; quá trần thì từ chối chứ không tự xóa bản cũ của bạn.
- **Trích dẫn cũ không bị lén trỏ sang chữ mới:** mọi neo trích dẫn của file bị đánh dấu “hết hạn” ngay tại bản cũ của nó — vẫn đọc được neo cũ để đối chiếu, không bao giờ tự gắn sang nội dung mới. (mã: `MarkAnchorsStale`, `:443`)

### 3. Neo trích dẫn: ghim đúng đoạn chữ, không ghim vị trí

- Neo (anchor) ghim vào **bản nội dung đang sống** kèm số bản + đoạn từ byte nào dài bao nhiêu + dấu vân tay của đúng đoạn đó — neo nhận diện nội dung, không phải “dòng 5 của file”. Số bản sai hoặc đoạn vượt ra ngoài → từ chối trước khi ghi gì. (mã: `CreateAnchor`, `:1949-2000`)
- Neo hết hạn vẫn giữ nguyên số bản và đoạn đã ghim, báo là hết hạn — không bao giờ nối lại vào chữ mới. File bị xóa thì quan hệ của nó không còn xem được → từ chối thẳng thay vì giả vờ “không có gì”.

### 4. Đổi tên/di chuyển/chép: đổi vỏ, giữ ruột, kiểm 2 số

- Đổi tên, di chuyển, chép file/thư mục đều kiểm tra 2 số cùng lúc: số của cả cây và số của chính nút đó — ai sửa trước thắng, người tới sau báo đụng. (mã: `RenameNode`/`MoveNode`/`CopyNode`, `:1400-1535`, `expectedTreeRevision` + `expectedNodeRevision`)
- Xóa có xem trước: báo đúng “xóa sẽ chôn những gì” rồi mới chôn — chôn cả nút và mọi con cháu đang sống thành một nhóm mộ chung. (mã: xem trước `:1537-1563`, `DeleteNode`, `:1570-1635`)
- Nhặt lại cả nhóm: chỉ nhặt được khi mộ còn nguyên và tên cũ chưa có ai dùng — mộ không bao giờ tự sống lại thành “đang dùng”. Danh sách mộ sắp xếp cố định để đối chiếu ổn định. (mã: `RestoreNode`, `:1641-1735`, `ListTombstones`, `:1738-1759`)

### 5. Xóa thật: việc riêng, không lẫn với chôn

- Xóa vĩnh viễn (purge) là một hành động riêng sau khi chôn, cần xác nhận riêng — không bao giờ lẫn “chôn” với “xóa thật”. Xóa xong là mất hẳn, nên trước đó có báo cáo “xóa sẽ mất gì”. (mã: báo cáo `:1763-1816`, `PurgeNode`, `:1827-1898`)
- Hồ sơ nào đã vào sổ xóa vĩnh viễn thì cấm đăng ký lại (đã gặp ở 3.1 mục 5.4 và 3.2 mục 4).

### 6. Sao lưu và mang ra ngoài: niêm phong cả két

- Sao lưu chụp mọi bản của mọi nút (kể cả đã chôn) rồi niêm phong cả két thành một — bản nào không giải mã được thì từ chối cả lần sao lưu, không cho ra bản sao lưu thiếu bytes của bạn. Bộ nhớ đệm xóa ngay sau khi ghi xong. (mã: `CaptureBackup`/`RestoreBackup`, `:454-566`)
- Mang một nhánh ra ngoài (export) là đường riêng có kiểm tra; đọc nội dung luôn chỉ đúng bản đã chốt. (mã: `ExportNode`, `:667+`, `ReadContent`, `:567+`)

### 7. Mẫu thiết kế dùng lại được (tên pattern chỉ để tra cứu)

- **Kiểm 2 số (cây + nút):** xung đột phát hiện ở cả tầm toàn cây lẫn từng nút — cùng họ OCC Stage 2.
- **Thêm bản mới, không sửa bản cũ (append-only revisions):** lịch sử không bao giờ bị viết đè.
- **Neo hết hạn chứ không nối lại (stale, never rebound):** trích dẫn cũ là bằng chứng lịch sử, không phải con trỏ sống.
- **Chôn cả nhóm, nhặt cả nhóm, xóa thật việc riêng:** ba trạng thái sống → mộ → mất hẳn, mỗi bước một xác nhận.
- **Sao lưu niêm phong cả két:** một byte không đọc được là từ chối cả két, không sao lưu thiếu.

## Flow 3.6 — Dán nhãn lên đúng đoạn chữ `[x]` detailed

> **Câu chuyện business:** Bạn mở file ghi chú trong bàn làm việc (3.5), bôi đen một đoạn và dán nhãn “đây là Ý định / Thói quen / Câu hỏi...”. Cái nhãn đó là một hồ sơ riêng: nó trỏ đúng đoạn chữ đã ghim (neo còn sống), mang nhãn của bạn, và giữ lịch sử ai sửa gì. AI cũng có thể gợi ý nhãn, nhưng gợi ý của AI phải chờ bạn duyệt — không tự thành nhãn chính thức.

### 1. Nhãn là hồ sơ riêng, neo sống là bắt buộc

- Tạo nhãn phải chỉ đúng một neo còn sống của đúng file đó — neo hết hạn, file bị xóa, neo không tồn tại đều bị từ chối ngay từ cửa. Nhãn không sao chép chữ nguồn, không ghi gì vào chỉ mục — chữ ở yên trong file, nhãn chỉ trỏ tới. (mã: `RequireLiveAnchor`, `CognitiveAnnotationService.cs:406-426`)
- Mỗi nhãn có số bản riêng và lịch sử chỉ thêm không sửa (append-only); tạo mới mà trùng tên → từ chối chứ không ghi đè. (mã: tạo qua `Create`, `:30-62`, ghi `expectedRevision: 0`)
- Vùng của nhãn cố định là “workspace”, tách khỏi vùng tri thức — nhãn là chuyện của bàn làm việc, không lẫn vào nguồn đọc ngoài.

### 2. Hai cửa ra đời: bạn dán và AI gợi ý

- **Bạn dán:** nhãn của bạn có hiệu lực ngay (Accepted). Người ghi nhãn là chủ, lấy từ phiên đăng nhập. (mã: `Create` với `ExecutorOf(context)`, nguồn gốc `Owner`)
- **AI gợi ý:** việc gợi ý (structuring job) chỉ được tạo nhãn ở trạng thái chờ duyệt (Pending), ghi rõ nguồn gốc “AI gợi ý”. Gợi ý không bao giờ tự thành nhãn chính thức. (mã: `CreateModelSuggestion`, nguồn gốc `AiSuggestion` + `Pending`)
- Dù cửa nào, các trục nhận thức (loại, tác giả, cách hình thành, bằng chứng, tầng) thiếu thì giữ “không biết”, không đoán — giữ nguyên tắc Stage 2.

### 3. Sửa nhãn và duyệt gợi ý: ghi thêm dòng lịch sử, không sửa quá khứ

- **Sửa nhãn (Correct):** mở đúng bản đang có, đổi trường nào thì đổi, rồi **ghi thêm một dòng lịch sử** (ai sửa, lúc nào, vì sao) thay vì sửa dòng cũ. Số bản không khớp → báo đụng độ, không ghi đè. (mã: `Correct`, `:190-224`, `AppendVersion`, `:429-454`, sai bản → `CognitiveAnnotationConflictException`)
- **Duyệt gợi ý (Review):** chỉ gợi ý đang chờ mới được duyệt. Đồng ý → thành Accepted; từ chối → phải ghi lý do, thành Rejected. Mỗi quyết định cũng là một dòng lịch sử mới, giữ nguyên trạng thái cũ trong dòng đó để đối chiếu. (mã: `Review`, `:226-263`, từ chối bắt buộc `Reason`)
- Lịch sử có trần số dòng — đầy thì từ chối, không tự xóa dòng cũ của bạn.

### 4. Đọc và liệt kê: chỉ chủ, đúng bản

- Chỉ chủ vault được liệt kê/đọc nhãn; đọc đúng bản đã chốt (hoặc bản bạn chỉ định). Tên không đúng định dạng hoặc hồ sơ không còn → trả “không có”, không dò la. (mã: `List`, `:134-144`, `Read`, `:146-168`)
- Nhãn là một “đối tượng được gắn vòng đời” như tri thức (đã gặp ở Stage 2 mục Flow 2.3): có thể gắn nhắc nhở/theo dõi lên nhãn, và tìm kiếm Stage 4 đọc được nhãn để hiểu đoạn chữ đó là gì.

### 5. Mẫu thiết kế dùng lại được (tên pattern chỉ để tra cứu)

- **Trỏ neo sống, không sao chép chữ:** nhãn nhẹ, chữ ở một nơi duy nhất — sửa chữ thì neo hết hạn chứ nhãn không ẵm chữ cũ đi lung tung.
- **Hai cửa ra đời, một cửa hiệu lực:** bạn dán thì hiệu lực ngay; AI gợi ý thì chờ duyệt — cùng họ proposal Stage 2 (agent đề xuất, owner duyệt).
- **Lịch sử chỉ thêm không sửa:** mọi sửa/duyệt là dòng mới mang người-lúc-lý do; quá khứ là bằng chứng, không phải nháp.

## Flow 3.7 — Mở file ra trình duyệt sửa rồi cất về `[x]` detailed

> **Câu chuyện business:** Bạn muốn sửa file trong vault bằng trình duyệt: bấm `open`, trình duyệt mở một trang soạn thảo, sửa xong bấm lưu là chữ chạy về vault. Nguy hiểm: trang web là đất của kẻ tấn công (trang khác nhúng vào, đọc trộm, giả chữ ký). Nên cây cầu này (bridge) chỉ là một máy chủ web tí hon **tự viết, chỉ nghe trong máy bạn**, mỗi lần mở là một phiên dùng một lần gắn đúng file + đúng bản + đúng lần mở khóa — khóa vault là cầu sập ngay.

### 1. Mở cầu: nghe trong máy, mỗi lần một cổng, một phiên

- Lệnh `open` dựng một máy chủ HTTP chỉ nghe địa chỉ loopback (`127.0.0.1`) với cổng ngẫu nhiên — máy khác trong mạng không tới được. Kèm một phiên (session) có mã bí mật riêng, hạn dùng, và ghi rõ: file nào, bản nội dung số mấy, mở ở lần mở khóa số mấy (`UnlockEpoch`). (mã: `DocumentBridgeServer.Start`, `DocumentBridgeServer.cs:70-76`; phiên: `DocumentSession`)
- Máy chủ tự viết từng byte HTTP, chỉ hiểu vài đường cố định (`/`, `/app.js`, đọc trang, lưu). Không framework web nặng — ít code là ít chỗ sai. Đường có dấu `?`/`#`, header `Host` không đúng cổng, `Origin` lạ → từ chối ngay (`cross_origin`, `invalid_request`). Trang khác không được nhúng hay gọi hộ. (mã: `RouteAsync`, `:322-336`; `ValidateTransport`)
- Vòng giám sát 0.5 giây kiểm tra một lần: vault bị khóa (số lần mở khóa đổi) hoặc hết hạn phiên → sập cầu ngay, trang đang mở thành hết hiệu lực. (mã: `MonitorSessionAsync`, `:166-203`, lệch `UnlockEpoch` → `Stop`)

### 2. Xem: đúng bản đã mở, hết hạn thì thôi

- Trang soạn thảo chỉ được xem đúng bản đã mở: mỗi lần xin trang mới, cầu đọc lại file ở đúng bản đó qua đường chủ vault và đối chiếu số bản + độ dài + lần mở khóa — lệch là báo hết hiệu lực. (mã: `ReadDocumentPageAsync`, `:501-613`, lệch epoch → `session_expired`, lệch bản → `workspace_not_found`)
- Phiên hết hạn → mọi nút đều trả “phiên đã hết, mở lại từ đầu”. Mã phiên hết hạn thì tự hủy, không dùng lại.

### 3. Lưu: kiểm 3 cửa, không đổi thì không ghi

Lưu phải qua 3 cửa theo thứ tự — rớt cửa nào dừng cửa đó, chữ trong RAM xóa sạch sau mỗi lần: (mã: `SaveDocumentAsync`, `:686-800`)

1. **Cửa phiên:** hết hạn là từ chối (`session_expired`).
2. **Cửa số bản:** số bản bạn gửi phải bằng đúng số bản lúc mở — ai sửa file sau lưng bạn (hoặc bạn mở 2 tab) thì người tới sau báo `workspace_conflict`, kèm lời dặn “mở lại để thấy bản mới; nháp vẫn còn trong trang này”, không ghi đè.
3. **Cửa vault:** lưu qua đường chủ vault kèm số lần mở khóa — khóa giữa chừng thì vault từ chối ở phía trong, cầu chỉ chuyển tiếp mã lỗi thật.
- **Không đổi thì không ghi:** chữ gửi lên mà trùng đúng bản đang có (cùng độ dài + dấu vân tay) thì trả “unchanged”, không tạo bản mới rác. Lưu xong phiên tiến lên số bản mới; nội dung gửi đi được mã hóa đúng định dạng mặt hiển thị (CSV kiểm tra riêng, sai là `invalid_csv`) rồi xóa khỏi RAM. (mã: `:741-767`, `ZeroMemory(encoded)`)

### 4. Vì sao không dùng trình duyệt làm nơi làm việc chính

- Cầu này chỉ là “cửa sổ soạn thảo có thời hạn”, không phải workbench: không quản lý file, không giữ cache, không hứa gì về bộ nhớ trình duyệt — bạn đọc trong ARCHITECTURE/TR03: trình duyệt không bao giờ là nơi giữ key/vault/quyền.
- Mọi quyền vẫn nằm ở vault: cầu chỉ chuyển tiếp đúng 2 việc (đọc đúng bản, lưu đúng bản) qua đường ống chủ; hết phiên/khóa là hết quyền, không sót.

### 5. Mẫu thiết kế dùng lại được (tên pattern chỉ để tra cứu)

- **Máy chủ tối giản tự viết cho việc nhỏ:** ít đường, ít header, từ chối mặc định — thay vì kéo framework rồi cấu hình tắt bớt.
- **Phiên gắn 3 thứ (file + bản + lần mở khóa):** mọi thao tác đối chiếu cả 3, lệch một là dừng — cùng họ “kiểm lại” của Stage 1 và 3.1.
- **Ràng Host/Origin + loopback + cổng ngẫu nhiên:** trình duyệt khác/trang khác/máy khác đều bị chặn ở cửa vận chuyển.
- **Không đổi thì không ghi + xóa RAM sau mỗi lần:** tránh bản rác và tránh sót chữ trong bộ nhớ.

---

## Đã xong cả 7 flow

- Đi đúng thứ tự 3.1 → 3.7 theo mạch “nhận quen → hỏi thăm → đọc phiên chat → giữ nguyên văn → bàn làm việc → dán nhãn → mở ra trình duyệt”.
