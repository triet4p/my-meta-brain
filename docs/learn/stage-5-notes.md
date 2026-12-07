# Stage 5 — Người gác nhà: một chủ, bốn vòng tuần, két dự phòng `[x]` detailed

> **Câu chuyện business:** Các stage trước lo “nhớ đúng”. Stage này lo “nhà cửa”: đảm bảo CLI và agent nối vào **cùng một tiến trình phục vụ** (không hai ông chủ ghi đè nhau), 4 việc nền (đọc nguồn, dựng chỉ mục, nhắc việc, việc tổng hợp) chạy đều mà không giành nhau, sao lưu mở được bằng chính mật khẩu của bạn, xóa thật thì không ai đào lên được, nâng cấp định dạng không mất chữ, cài đặt không đụng gì vào quyền hệ thống.

---

## Flow 5.1 — Một nhà, một chủ: ai ghi, ai dừng `[x]` detailed

### 1. Vì sao phải một tiến trình phục vụ?

- CLI của bạn và cầu nối agent (MCP) là hai chương trình riêng. Nếu mỗi bên tự mở vault và giữ chìa riêng, hai bên ghi đè sổ cái của nhau (split-brain), bên này khóa mà bên kia không biết. Nên cả hai cùng trỏ vào **một tiến trình nền duy nhất**; mở/đóng bên này không tắt host khi bên kia đang dùng. (mã: `InstanceLifecycle`, tài liệu chia sẻ, `InstanceLifecycle.cs:7-14`; Stage 1 mục 0.2)

### 2. Hai người mở cùng lúc chỉ một người thắng

- Ai mở host phải “giành quyền mở” bằng khóa file (`host.start.lock`) — hai lần bấm cùng lúc thì một bên thắng, một bên gắn vào host đã chạy. Không bao giờ có hai “ông chủ” ghi cùng lúc. (mã: `AcquireStartClaim`, `InstanceLifecycle.cs:405-421`; `StartAsync` serialize concurrent callers, `:217-223`)

### 3. Nhận mặt host bằng PID + giờ sinh, không tin PID suông

- Hồ sơ host ghi cả **mã tiến trình lẫn giờ nó sinh ra**. Lệnh dừng kiểm tra cả hai: nếu hệ điều hành đã tái chế mã số cho tiến trình khác (PID reuse) mà giờ sinh khác → không nhầm, không giết nhầm tiến trình lạ. (mã: `WriteIdentity`/`IsProcessRunning`, `ServiceRuntime.cs:70-115`)
- Hồ sơ hỏng/chữ xấu → coi như không có host, không đoán. Lệnh dừng là một file trong thư mục runtime của đúng instance đó — chỉ tới được host của instance đó, không lan sang instance khác. (mã: `ReadIdentity` trả null khi xấu, `:126-154`; `RequestStop`, `:161-165`)
- Thay host mới thì xóa lệnh dừng tồn đọng của đời cũ — không thừa kế lệnh dừng của người tiền nhiệm. (mã: `ClearStopRequest`, `:61-68`)

### 4. Lỗi nói tiếng người, quyền giữ nguyên

- Mọi lỗi vòng đời là mã máy ổn định + việc tiếp theo cho chủ làm — mã lỗi là danh tính của lỗi, không phải câu văn trang trí. (mã: `InstanceStatus`, `InstanceLifecycle.cs:50-70`)
- Vòng đời chỉ tạo file thường với quyền thường của tài khoản chủ, **không đổi quyền/owner nào**, không đụng registry/autostart/service hệ thống. (mã: remark, `:15-18` — giữ cam kết “máy thật an toàn” của dự án)

---

## Flow 5.2 — Bốn vòng tuần tra, một luật chung `[x]` detailed

### 1. Luật chung của mọi vòng nền

- **Khóa là nghỉ:** chỉ chạy khi vault đang mở; khóa giữa chừng là dừng gọn, không tự mở khóa để làm tiếp. (mã: kiểm tra `State == "unlocked"` + `RefreshCancellation` mỗi vòng, `SourceRefreshBackgroundService.cs:47-52`)
- **Nhường chủ:** vòng nền chỉ làm khi không có yêu cầu nào của bạn đang giữ cổng chung; bạn bấm gì là vòng nền lùi. Vào cổng rồi mà số lần mở khóa đã đổi (khóa-mở lại giữa chừng) thì bỏ lượt, lấy mẫu lại — không làm trên phiên đã chết. (mã: `BackgroundRefreshGate.TryEnter` + so `LockEpoch`, `:61-87`; Stage 3 mục 3.2)
- **Hỏng thì vòng sau làm lại từ dấu cũ:** lượt chạy lỗi fail-closed (state hỏng, nhật ký rách) không giết vòng lặp — vòng sau đọc tiếp từ checkpoint đã chốt, không trùng, không sót. (mã: bắt `IOException`/`InvalidDataException` rồi bỏ qua, `:114-119`)

### 2. Bốn vòng, mỗi vòng một việc

- **Đọc nguồn nền (5 giây/lượt):** đi đúng lượt `source-refresh` như bạn bấm tay — cùng luật opt-in, cùng phủ quyết, cùng checkpoint. (mã: gọi `SourceRefreshOperation` qua handler, `:92-98`)
- **Dựng chỉ mục đoạn văn:** gom các lần sửa bàn làm việc thành đợt dựng incremental; đường dẫn model chỉ nhớ trong RAM, khóa máy là quên — mở sau phải chỉ lại. (mã: `WorkspacePassageIndexBackgroundService` — `ObserveExplicitModelDirectory`, `RequestAfterSuccessfulMutation`)
- **Nhắc việc đúng giờ:** vòng thời gian riêng, không giữ key/hàng đợi/dữ liệu ý định — mỗi lượt chỉ vào thao tác vault bình thường rồi gọi đúng thao tác lịch của chủ. (mã: `IntentionScheduleBackgroundService.cs:7-11`)
- **Việc tổng hợp theo lịch (opt-in):** cùng một vòng 5 giây, đánh giá lịch đã lưu bằng đúng thao tác chủ bấm tay: lịch bật và tới giờ thì chạy **tối đa một việc có trần**, còn không thì thôi. Vòng này không giữ chính sách riêng, không giữ key/hàng đợi. (mã: `SynthesisScheduleBackgroundService.cs:7-27`)
- **Việc trễ không bao giờ trả bù dồn:** cửa sổ tới hạn tiến từ lúc xong mỗi lượt — lượt trễ vì khóa/mất điện/việc trước còn chạy thì bỏ, không xếp hàng chạy bù ồ ạt. (mã: due window advanced from finish, `:23-25`)

---

## Flow 5.3 — Két dự phòng: niêm phong cả két, khôi phục sạch quyền `[x]` detailed

**Entrypoints:** `VaultBackupService` (sao lưu/khôi phục) — hồ sơ bàn làm việc đã gặp ở 3.5 mục 6.

### 1. Sao lưu là một file niêm phong

- Một lần sao lưu là một file mã hóa giữ ảnh chụp đúng bản của mọi hồ sơ (đúng ID, đúng vùng, đúng số bản, đúng bytes đã lưu). Vật liệu mở két trong file sao lưu chính là thứ bọc bằng mật khẩu đã nằm ở header vault đang sống — **bạn mở bằng passphrase hoặc mã khôi phục, không ai khác mở được**. (mã: `VaultBackupService.cs:107-117`)
- Bản nào không giải mã được thì từ chối cả lần sao lưu — không cho ra bản sao thiếu chữ của bạn (đã gặp ở 3.5).

### 2. Khôi phục là dựng lại dữ liệu, không dựng lại quyền

- Khôi phục dựng đúng ID/vùng/bản/quan hệ/nguồn/vòng đời/ý định/lưu trữ/trạng thái xóa — nhưng **không dựng lại quyền đang sống**: không grant, không session, token đã dùng rồi vẫn là đã dùng. Két mới không thừa hưởng “ai đang được vào” từ két cũ. (mã: `:118-125`)
- Trạng thái vận hành đi cùng ảnh chụp để két khôi phục là két đầy đủ; ảnh chụp trước khi xóa thật vẫn giữ đúng bytes kiểm toán của thời điểm đó — sao lưu là sự thật của lúc chụp, không viết lại lịch sử. (mã: `:27-31`)

---

## Flow 5.4 — Xóa thật có sổ: đặt chỗ vĩnh viễn, không đào lên được `[x]` detailed

### 1. Sổ xóa đặt chỗ ID mãi mãi

- Muốn xóa thật phải ghi ý định vào sổ xóa (tối đa 1000 ý định, mỗi ý tối đa 1024 hồ sơ liên lụy, lý do tối đa 1000 chữ). ID đã vào sổ — kể cả đang xóa dở đã xác nhận — thì mọi đường tạo/sửa/nhập/gán catalog sau này đều bị chặn: **không gì được sống lại dưới cái tên đó**. (mã: `IsPurged`, `OwnerPurgeLedger.cs:98-130`; `ReservedIdentifiers`, `:138-143`)
- Cơ quan giữ sổ chỉ kiểm tra sổ, **không đọc nội dung hồ sơ, không xóa gì** — việc xóa và chốt phạm vi nằm ở service khác. Sổ bẩn thì từ chối, không đoán. (mã: `OwnerPurgeLedgerAuthority`, `:75-81`)

### 2. Một sổ cho mọi loại, sao lưu cũng phải nghe sổ

- Xóa ở bàn làm việc ghi chung một sổ với hồ sơ tri thức — một cách ghi sổ, một luật sao lưu/khôi phục cho mọi ID đã xóa trong két. Khôi phục bản sao lưu phải lọc bỏ ID đã đặt chỗ, không “hồi sinh” qua đường sao lưu. (mã: `WorkspaceZoneId`, `:87-96`)
- Hồ sơ đã vào sổ xóa thì cấm đăng ký lại (đã gặp ở 3.1 mục 5.4, 3.2 mục 4, 3.5 mục 5: `resource_purged`).

---

## Flow 5.5 — Nâng định dạng không mất chữ: sửa ít, lùi được `[x]` detailed

**Entrypoints:** `VaultSchemaUpgradeEngine` — nâng schema kho mã hóa.

### 1. Chỉ sửa file cũ, giữ nguyên danh tính

- Nâng cấp chỉ viết lại file có định dạng nội dung cũ hơn bản build đang chạy (trạng thái ủy quyền scope, hồ sơ vòng đời, việc nền). Mỗi lần viết giữ nguyên ID, vùng, vỏ envelope, đúng số bản — danh tính, tác giả, quan hệ, vòng đời, trích dẫn lưu trữ không động đậy; chỉ đổi định dạng bên trong phong bì đã niêm. Vỏ chìa và mục lục không viết lại. (mã: `VaultSchemaUpgradeEngine.cs:42-51`)

### 2. Chụp điểm lùi mã hóa trước khi động tay

- Trước lần sửa đầu tiên, máy copy mọi file sẽ đổi vào **điểm lùi mã hóa** (`vault/rollback/<id>/files`). Nhật ký nâng cấp chỉ ghi tên file + số định dạng + số bản + dấu vân tay bản copy — không chữ, không chìa, không băm nội dung thường. (mã: `:53-55`; nhật ký `:24-29`)
- Bị giết giữa chừng: lần sau đọc nhật ký, thấy dở thì hoặc hoàn tất nốt lần ghi cuối (thay vì để nhật ký dở), hoặc lùi. Lùi về đúng vault của mình (sai mã vault là từ chối); file nào chủ đã đổi từ lúc đó thì giữ lại và báo bỏ qua, không đè. Lùi xong xóa điểm lùi. (mã: resume `:227-246`; `Rollback`, `:307-397`)

---

## Flow 5.6 — Cài đặt: xếp đồ gọn, không đụng hệ thống `[x]` detailed

### 1. Bố cục thư mục rõ ràng

- Một gốc cài đặt chứa từng ngăn: dịch vụ (`MetaBrain.Connections.exe`), CLI, MCP, file trạng thái, và dấu mốc thư mục dữ liệu. Cài CLI/UI/MCP riêng từng gói; thêm vào PATH là tùy chọn, không bắt buộc. Cài đè giữ thư mục dữ liệu cũ; gỡ theo từng ngăn (`cli`/`mcp`...). (mã: `InstallLayout`, `InstallCommand.cs:53-57`, `:147-174`, `:309-310`)
- Dịch vụ nền khởi động/dừng/báo trạng thái qua đúng bố cục này; đọc ống điều khiển từ bố cục đã cài. (mã: `ServiceHost`, `ServiceCommands`)

### 2. Không đụng quyền, không bám hệ thống

- Cài đặt chỉ tạo file/thư mục thường (thư mục gốc cài không được là lối tắt — là lối tắt thì từ chối), không đổi ACL/owner, không registry/autostart/task hệ thống. (mã: `CliSetup.cs:279-281`, `InstallCommand.cs:499-501`; cùng cam kết ở 5.1 mục 4)

---

## Mẫu thiết kế dùng lại được (tên pattern chỉ để tra cứu)

- **Một nhà một chủ + nhận mặt bằng PID-giờ-sinh:** không split-brain, không giết nhầm PID tái chế.
- **Mọi vòng nền một luật (mở mới chạy, nhường chủ, kiểm epoch, hỏng làm lại từ dấu):** bốn việc khác nhau nhưng cùng khung hành xử.
- **Việc trễ không trả bù:** cửa sổ tới hạn tiến từ lúc xong việc — bỏ lượt trễ thay vì dồn.
- **Sao lưu niêm phong cả két + khôi phục sạch quyền:** dữ liệu đầy đủ, quyền đang sống không theo sang.
- **Sổ xóa đặt chỗ vĩnh viễn:** xóa là xóa cả tên, sao lưu/khôi phục/đăng ký lại đều phải nghe sổ.
- **Nâng cấp sửa ít + điểm lùi mã hóa:** giữ danh tính, lùi được, file chủ đã đổi thì giữ lại báo bỏ qua.
