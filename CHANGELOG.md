# Lịch sử thay đổi

Thay đổi của `com.riseon.debug` theo [Keep a Changelog](https://keepachangelog.com/vi/1.1.0/) và [Semantic Versioning](https://semver.org/lang/vi/).

## [Unreleased]

- Generator đăng ký debug action và option không còn tự chèn assembly attribute linker, tránh trùng khi nhiều RiseOn generator cùng chạy trong một assembly.
- Consumers do not need to declare `AlwaysLinkAssembly`; remove any temporary consumer declaration after upgrading to this version.

## [3.0.2] - 2026-12-09

- Dev cài Serializables tối thiểu 3.0.1 đã được kiểm với các collection hiện dùng.

## [3.0.1] - 2026-12-07

### Thay đổi

- Dev tích hợp cài `com.riseon.utils` tối thiểu 5.1.3 để rename trong settings (Preview/Refactor/Undo qua CodeRename) chạy tiến trình phân tích bằng GC workstation, không vượt giới hạn 60 giây ở lần chạy đầu.

- Người kiểm chạy fixture input PlayMode bằng Camera.Render công khai và GameView; assertion vẫn kiểm thao tác chuột và triple-tap thật qua Input System.

- Dev cài Serializables tối thiểu 3.0.0 và Propositions tối thiểu 2.1.1 từ registry RiseOn; dev dùng flags và tools với cùng dependency graph đã kiểm cùng các pack của nhóm.

## [3.0.0] - 2026-12-06

### Sửa

- Dev nâng từ cấu hình đã Apply flags and tools bằng bản cũ phải bấm **Apply flags and tools** một lần sau khi nâng cấp; trang settings và lỗi trước Play/build nêu rõ cần sinh lại dữ liệu category cho Player.
- Người bảo trì dùng contract thao tác chung cho nút, xác nhận, Undo và thông báo; generator checks kiểm toàn bộ chuỗi source và README, cùng CHANGELOG [Unreleased].
- Dev dùng nhóm Debug của assembly sở hữu qua API PackageInfo.FindForAssembly chính thức trong Editor; generator không đọc Library hay quét asmdef. Dev bấm Apply flags and tools để lưu category của cả Others vào cấu hình Player; build chặn khi catalog chưa Apply flags and tools. Tác giả package khai displayName hợp lệ trong package.json của owner.
- Dev rời trang chỉ được hỏi Apply flags and tools/Discard khi authoring đã đổi trong lần mở hiện tại; Undo về trạng thái lúc mở trang bỏ câu hỏi.
- Dev đọc cùng nhãn Apply flags and tools ở status, nút, xác nhận và thông báo lỗi; kéo group/row bằng nhãn căn giữa, Drag row đứng trước các nút sắp xếp.
- Người bảo trì chạy test category mà không giữ registration thử trong catalog của các test kế tiếp.

### Thay đổi

- Dev cài Utils 5.1.1, Serializables 2.3.1 và Propositions 2.1.0 từ registry RiseOn.
- Dev đọc nhóm Others theo displayName package bỏ tiền tố RiseOn; code game dùng nhóm Game hoặc Category trên attribute. Caption bắt đầu bằng động từ, không lặp tên nhóm.
- Tác giả generator/custom registration truyền thêm category ở tham số cuối DebugCatalog.RegisterGenerated (null để Editor xác định từ source là tên assembly sở hữu) và build lại generator. Source assembly/member key giữ identity; package chứa analyzer riêng phải biên dịch lại theo chữ ký mới.
- Dev chọn Apply flags and tools / Revert authoring edits và Apply flags and tools/Discard khi rời trang; source refactor dùng source control riêng.
- Dev chuyển DebugSettings.asset cùng .meta sang Assets/RiseOn/Debug/Editor/Resources và compiler input sang Assets/RiseOn/Debug/Generated trước Apply flags and tools. Input Play riêng máy nằm Generated/Local. Tool không tự chuyển asset cũ.
- Dev sắp xếp tab/group/row bằng icon SDF chung của Utils; kéo từ nhãn Drag tab/group/row.
- Tester cuộn Others để đọc đầy đủ caption và form; widget giữ chiều cao nội dung khi đi cùng nút Pin.
- Tester mở menu bằng biểu tượng terminal vector ở bubble, theo theme và không phụ thuộc glyph font.

## [2.0.0] - 2026-12-05

### Phát hành

- Dev cài Utils 5.0.0, Serializables 2.3.0 và Propositions 2.1.0 từ registry RiseOn.

### Thay đổi

- Dev/tester thấy menu, console, controls, bubble và HUD theo light/dark của Editor, Android/iOS và Windows Player; theme đổi ngay trong overlay đang mở mà giữ state. Player khác giữ giao diện tối.
- Dev chỉnh nội dung bằng menu builder/attributes và sorting order trong settings (mặc định 25000, dải dev 20000–29999). Debug là công cụ non-Final nên không có View Prefab; trang settings bỏ picker Panel/USS. Apply giữ nguyên các tham chiếu Panel/USS đã lưu.
- Người cài nhận thêm dependency module Android JNI để đọc Configuration.uiMode.

### Sửa

- Dev/tester bật Capture hoặc đóng menu khi đang mở Severity/typed choices: dropdown được đóng trước khi CaptureReady báo sẵn sàng, không để lại UI nhận input; host cũng đóng dropdown khi tạm dừng hoặc hủy.
- Dev/tester thấy surface, chữ, hover và dấu chọn của dropdown theo light/dark khi đang mở và khi mở lại; theme chỉ áp lên panel riêng của Debug.
- Dev cài Git/local nhận hướng dẫn dependency Propositions 2.1.0 theo version/registry đúng với package.json; chỉ override file: khi chủ động phát triển dependency local.

### Nâng cấp

- Dev nâng cấp giữ nguyên settings rồi bấm Apply: các tham chiếu Panel/USS đã lưu vẫn được giữ. Trang Debug không còn picker để gán Panel/USS mới; dự án mới dùng giao diện mặc định. Menu builder, anchors, offsets, ngân sách logs, gestures và sorting order vẫn chỉnh được. Không cần đổi code SDK/declarations hay tạo EventSystem. Bản 2.0.0 dùng major cho việc bỏ picker Panel/USS.

## [1.0.0] - 2026-12-04

### Thêm

- Loại build Final/Tester/Marketing, lựa chọn theo request, CLI parser và adapter riêng; Editor Play selection riêng máy.
- Contract/flags/component giữ ở Final; Propositions authoring và CodeRename keys theo symbol.
- Source generator ship DLL cho private static typed declarations: actions/forms/options/custom VisualElement và preferences.
- Shell UI Toolkit, menu builder project layout, Others tự động, một placement, orphans, pins/collapse.
- Console buffer hữu hạn/viewer trong menu; FPS/frame interval/memory HUD; safe area, bubble 9 anchors, Capture/recovery.
- EditMode/PlayMode/generator checks và entry points batchmode trên bản chép.

### Sửa

- Giữ khóa và kết quả action theo stable member key khi availability dựng lại view; failure/cancellation chỉ mở khóa sau khi Task kết thúc.
- Gọi lại custom factory sau Pin/Unpin đã detach; owner giữ state cần persist ngoài view và dispose từng content khi detach.
- Drop-before cùng row đúng cả hai chiều; xóa container có nội dung xác nhận danh sách bị ảnh hưởng và giữ một Undo.
- Debug flags dùng SectionRows với + trên thanh, × ở row và xác nhận component/code usages trước xóa.
- Fade tab unscaled, khóa picking trong transition, xử lý chọn liên tiếp; preview UITK tự repaint mà không gọi gameplay callbacks.
- Helpers riêng một hàm dùng static local functions trong hàm sở hữu.

### Phát hành

- Dùng Propositions 2.1.0 chứa read-only accessors; các dependency RiseOn lấy theo version đã phát hành từ registry.
