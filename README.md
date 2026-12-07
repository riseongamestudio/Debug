# RiseOn Debug

Dev dùng `com.riseon.debug` để chọn loại Player, khai cờ compile-time và dựng menu công cụ bằng attribute. Final giữ API loại build/cờ/component; Tester và Marketing có menu UI Toolkit, console trong menu và stats HUD riêng.

Dev cài package từ registry RiseOn theo cấu hình bên dưới.

## Mục lục

- [Yêu cầu](#yêu-cầu)
- [Cài đặt](#cài-đặt)
- [Tổng quan](#tổng-quan)
- [Hướng dẫn nhanh](#hướng-dẫn-nhanh)
- [Thành phần](#thành-phần)
- [Lịch sử thay đổi](#lịch-sử-thay-đổi)
- [Giấy phép](#giấy-phép)

## Yêu cầu

| Phụ thuộc | Version | Cách có | Dùng cho |
|---|---|---|---|
| Unity | 6000.3 | Unity Hub | Dev chạy Editor/Player và UI Toolkit |
| Odin Inspector | Bản có license | Cài từ Asset Store | Dev sửa Settings, cây Propositions và numeric range; mọi assembly RiseOn cần Odin |
| com.riseon.utils | 5.1.3 | Tự cài theo package.json, registry RiseOn | Dev dùng SettingsSection, lựa chọn, Undo/save và CodeRename |
| com.riseon.propositions | 2.1.1 | Tự cài theo package.json, registry RiseOn | Dev khai cây cờ khi authoring và read-only accessors |
| com.riseon.serializables | 3.0.0 | Tự cài theo package.json, registry RiseOn | Dev chọn kiểu có policy |
| com.unity.inputsystem | 1.19.0 | Tự cài theo package.json, Unity Registry | Tester dùng gesture khôi phục overlay |
| com.unity.modules.uielements | 1.0.0 | Module có sẵn của Unity | Tester mở menu |
| com.unity.modules.androidjni | 1.0.0 | Module có sẵn của Unity | Tester dùng theme light/dark Android |
| com.unity.modules.jsonserialize | 1.0.0 | Module có sẵn của Unity | Dev lưu settings/prefs có kiểu |
| com.annulusgames.lit-motion | 2.0.2 | Tự cài theo package.json, OpenUPM | Tester dùng animation theo unscaled time |

“Tự cài” là Package Manager lấy dependency theo manifest, kể cả khi cài bằng Git URL. Odin có license được cài riêng; thiếu Odin chỉ còn các diagnostic Requirements.

## Cài đặt

Dev dùng clone local bằng `"com.riseon.debug": "file:D:/Unity/Projects/Debug"`, đổi đường dẫn tới clone của mình. Các dependency RiseOn trong package.json lấy theo version từ registry, gồm Propositions 2.1.1; dev thêm các scoped registry bên dưới cho cả cách cài local/Git. Khi phát triển đồng thời một dependency, dev có thể chủ động override riêng dependency đó bằng `file:` trong manifest của project thử.

Dev dùng cấu hình registry sau:

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.annulusgames"] }
  ],
  "dependencies": { "com.riseon.debug": "3.0.1" }
}
```
<!-- /riseon:self-install -->

Git URL: `https://github.com/riseongamestudio/Debug.git`. Package Manager lấy các dependency theo version trong package.json từ registry như trên, gồm Utils 5.1.1, Serializables 3.0.0 và Propositions 2.1.1; dev cài Odin riêng.

## Tổng quan

`Final=0`, `Tester=1`, `Marketing=2` là ba ngữ nghĩa cố định. Dev đọc `DebugSdk.BuildType`, `DebugSdk.IsEnabled(DebugFeature.Console)` và `DebugFlags.<Key>` trước Boot/Awake. Game/pack sở hữu policy SDK, save, camera và ý nghĩa lệnh.

Dev cấu hình tại **Project Settings > RiseOn > Debug**. Mở trang không tạo asset. **Create Debug settings**, rồi **Apply flags and tools** để tạo cấu hình và compiler input. Apply flags and tools sinh cờ cho cả ba loại, không sửa callers. Thay đổi chưa Apply flags and tools chặn Play/build.

Editor Play mặc định Tester, lưu riêng máy và cần chờ compile khi đổi. Bấm **Build / Build And Run** mở lựa chọn ba loại ngang nhau, không nhớ lần trước. Cancel không build. Final chặn Development/Script Debugging/Autoconnect Profiler/Deep Profiling.

## Hướng dẫn nhanh

1. Dev cài Odin/dependencies, tạo settings rồi Apply flags and tools.
2. Dev thêm key/cây trong Debug flags. Lá **Build type is** kết hợp And/Or/Not/AtLeast/AtMost/True/False; External chỉ dùng cây đọc được hoàn toàn lúc build. Runtime leaf/null/cycle là lỗi.
3. Dev đặt declarations trong assembly riêng tham chiếu `RiseOn.Debug.Tools`, gate `ODIN_INSPECTOR` và `UNITY_EDITOR || DEBUG_TOOLS`. Class phải `static partial`; xem [ví dụ widgets](Runtime/Tools/README.md).
4. Dev kéo phần tử trong Menu builder để sắp tab/group/row. **Others** cuối menu luôn chứa phần chưa có placement, nhóm theo displayName package bỏ tiền tố RiseOn, tìm theo nhóm/nhãn. Dev đặt caption bắt đầu bằng động từ và không lặp tên nhóm; attribute Category ghi đè nhóm cho code game, mặc định Game khi không nằm trong package. Tác giả package khai displayName hợp lệ trong package.json của package sở hữu assembly. Editor dùng API PackageInfo.FindForAssembly để xác định owner; generator không đọc Library. Dev bấm Apply flags and tools sau khi thêm declaration hoặc đổi displayName để lưu category của cả Others cho Player Tester/Marketing. Rename member giữ placement cũ ở trạng thái orphan; chọn Reattach hoặc Remove. Ctrl+Z hoàn tác layout.
5. Tester bấm bubble để mở; stats HUD mặc định hiện. Marketing có bubble nhưng HUD mặc định ẩn. Capture đóng dropdown đang mở, giấu UI Debug và dừng stats sampling; triple tap góc trên trái khôi phục. Game tự nối `StateChanged` để gate input/pause theo nhu cầu.

Custom builder tạo options như bình thường rồi gọi adapter:

```csharp
var type = RiseOn.Debug.Editor.DebugBuild.ParseArguments(System.Environment.GetCommandLineArgs());
var report = RiseOn.Debug.Editor.DebugBuild.BuildPlayer(options, type);
```

CLI của entry point game nhận `-riseonBuildType Final|Tester|Marketing`; thiếu argument là Final, sai/lặp/thiếu value là lỗi. Native Unity `-build` không đi qua adapter: chỉ dùng Final; non-Final phải dùng `-executeMethod` với entry point trên. Dev không thêm symbols Debug vào Player Settings/Build Profile.

Đổi tên flag: **Preview renames → xem callers → Refactor → Apply flags and tools**. Refactor dùng CodeRename theo symbol, chỉ viết preview còn hợp lệ. Dev bấm Revert authoring edits để khôi phục authoring trên máy; scripts đã refactor không bị hoàn tác. Khi rời trang có thay đổi authoring trong lần mở hiện tại, dev chọn Apply flags and tools hoặc Discard authoring edits. Chỉ mở xem authoring đang pending không hiện câu hỏi; thay đổi đó vẫn cần Apply flags and tools trước Play/build. ID của component giữ nguyên khi đổi key. Xóa flag đang dùng bị chặn.

## Thành phần

| Thành phần | Việc | Chi tiết |
|---|---|---|
| Contract/flags | Đọc loại build, const flags, bật/tắt object trong Awake; giữ ở Final | [Runtime](Runtime/README.md) |
| Tools | Widgets, menu/layout, console, stats, Capture/prefs; non-Final | [Tools](Runtime/Tools/README.md) |
| Editor | Apply flags and tools và rename, request adapter và settings/menu builder | [Editor](Editor/README.md) |
| Generator | DLL Roslyn đi kèm; người dùng không cần .NET SDK | [Đóng góp](https://github.com/riseongamestudio/Debug/blob/v3.0.0/CONTRIBUTING.md) |

Overlay mặc định **25000**, chỉ nhận **20000–29999**; dev chỉnh trên trang Debug. Bubble mặc định Top Right, HUD Top Left, offset 16 UI units. Đây là lựa chọn RiseOn. Ngân sách thử: 500 logs, tổng 1 MiB text kể cả pending, 8 KiB/entry, stats 4 Hz; object overhead nằm ngoài text budget. Gesture 3 tap/0.75 s/80 UI units và fade 150 ms là mốc thử, cần nghiệm thu trên thiết bị của game.

Dev dùng giao diện do pack sở hữu: Debug là công cụ non-Final nên không có View Prefab hay picker Panel/USS. Menu builder và attributes vẫn cấu hình nội dung. Các tham chiếu Panel/USS đã lưu vẫn được giữ qua Apply flags and tools.

Dev kiểm theme menu, console, controls, bubble và HUD theo Editor skin trong Play/preview; Android theo Configuration.uiMode, iOS theo appearance của Unity view controller, Windows Player theo AppsUseLightTheme. Overlay kiểm lại mỗi 0,25 giây unscaled; đổi theme giữ nội dung/state hiện tại, kể cả dropdown Severity/typed choices đang mở. Đóng menu cũng đóng dropdown; mở lại menu giữ giá trị đã chọn. Player trên nền tảng khác giữ giao diện tối hiện có.

UI Toolkit hoạt động khi không có EventSystem. Debug không tạo/sửa EventSystem, action map, timeScale hoặc Android Back. Dev xử lý lỗi module input hiện hữu tại scene của mình. FPS là frame/unscaled time; ms/frame là frame interval. HUD ghi đúng counter Total Used Memory (MiB/N/A), không đo toàn bộ process memory.

## Lịch sử thay đổi

Xem [CHANGELOG.md](CHANGELOG.md).

## Giấy phép

MIT, xem [LICENSE.md](LICENSE.md).
