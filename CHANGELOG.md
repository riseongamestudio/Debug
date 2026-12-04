# Lịch sử thay đổi

Thay đổi của `com.riseon.debug` theo [Keep a Changelog](https://keepachangelog.com/vi/1.1.0/) và [Semantic Versioning](https://semver.org/lang/vi/).

## [Unreleased]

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