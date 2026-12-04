# Lịch sử thay đổi

Thay đổi của `com.riseon.debug` theo [Keep a Changelog](https://keepachangelog.com/vi/1.1.0/) và [Semantic Versioning](https://semver.org/lang/vi/).

## [Unreleased]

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
