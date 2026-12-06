# Công cụ và declarations

Dev đóng góp từ assembly riêng reference `RiseOn.Debug.Tools`, defineConstraints `ODIN_INSPECTOR` và `UNITY_EDITOR || DEBUG_TOOLS`. Runtime generator gọi private member qua helper trong static partial class; không cần đăng ký thủ công. Không đặt cheat implementation vào production assembly.

```csharp
using System.Collections.Generic;
using System.Threading.Tasks;
using RiseOn.Debug;
using UnityEngine.UIElements;
using Range = Sirenix.OdinInspector.PropertyRangeAttribute;

internal static partial class Diagnostics {
    private static readonly DebugPreference<int> amount = new(100);
    private static int balance;
    [DebugAction("Log state")] private static void LogState() { UnityEngine.Debug.Log("Ready"); }
    [DebugAction("Add amount")] private static DebugResult Add(int value) { balance = checked(balance + value); return DebugResult.Success("Fixture balance: " + balance); }
    [DebugAction("Run fixture")] private static Task<DebugResult> Run(int level, bool reset, string note) { return Task.FromResult(DebugResult.Unavailable("Connect the game fixture")); }
    [DebugAction("Reset fixture", Confirmation = "Reset this fixture only?")] private static DebugResult Reset() { return DebugResult.Unavailable("Connect the game fixture"); }
    [DebugOption("Enable fixture")] private static bool Toggle { get; set; }
    private enum Mode { Front, Side }
    [DebugOption("Select camera mode")] private static Mode CameraMode { get; set; }
    [DebugOption("Select value", Choices = nameof(Choices))] private static int Selected { get; set; }
    private static IReadOnlyList<DebugChoice<int>> Choices() { return new[] { new DebugChoice<int>("First", 0), new DebugChoice<int>("Second", 1) }; }
    [DebugOption("Set seed")] private static int Seed { get; set; }
    [DebugOption("Set speed"), Range(.5, 2)] private static float Speed { get; set; }
    [DebugOption("Set note")] private static string Note { get; set; }
    [DebugOption("Show status")] private static string Status => "Ready";
    [DebugElement("Show preview")] private static VisualElement Preview() { return new Label("Owner content"); }
}
```

Dev đặt caption bắt đầu bằng động từ, bỏ tên pack/nhóm khỏi caption. Editor tìm package sở hữu assembly qua API PackageInfo.FindForAssembly, bỏ tiền tố RiseOn trong displayName để nhóm Others; dev bấm Apply flags and tools để lưu category cho cả phần tử chưa đặt vào layout; Player chỉ đọc category đã Apply flags and tools hoặc Category tường minh trên attribute; code game mặc định nhóm Game và có thể đặt Category riêng trên attribute. Source assembly và member key vẫn dùng cho identity và tooltip.

Đây là fixture minh họa hình dạng declaration. Game thay thân lệnh bằng outcome thật. Action hỗ trợ void/DebugResult/Task/Task<DebugResult>, không/một/nhiều tham số bool/int/float/string/enum. Option hỗ trợ các kiểu đó; chỉ getter thành label. `DebugParameter(Choices = nameof(Provider))` chọn value list cho tham số. Provider trả IReadOnlyList<DebugChoice<T>>, labels phải rõ và duy nhất. Không hỗ trợ overload, generic/instance/indexer/object graph. Range là Odin PropertyRange trên property.

Dev đặt `Availability = nameof(Ready)` trên attribute; method static không tham số trả `DebugResult`. Pack kiểm trước getter và khi bấm; Unavailable hiện lý do. Async giữ khóa theo stable member key suốt phiên, kể cả khi availability dựng lại view; exception/cancellation hiện Failed; không timeout/retry hoặc replay action khi khởi động.

Custom factory trả VisualElement; owner unsubscribe/dispose khi DetachFromPanelEvent. Menu giấu toàn bộ custom content khi Capture; availability mất thì detach nội dung để owner bỏ reference scene. Preview EditMode không gọi factory/getter/setter/action/provider của owner; custom content thật xem trong Play.

Tester pin phần tử sang Pinned giữ cùng cell và state theo member, không nhân đôi callback. Custom content được detach/dispose rồi gọi factory mới khi Pin/Unpin; owner giữ state cần sống qua remount bên ngoài VisualElement. Form inputs và khóa action không phụ thuộc lifetime custom view. Chuyển tab fade unscaled, giữ content gắn panel và khóa picking trong lúc rời tab cũ. Collapse, tab, vị trí bubble chuẩn hóa trong safe area và input form nhớ riêng app/type/member/schema. Project layout chỉ thay từ settings. Đổi label tab/group không đổi ID; member rename tạo orphan. Form nhớ input, không nhớ kết quả lệnh.

`DebugPreference<T>` chỉ chứa giá trị bool/int/float/string/enum. Khai static field có default trong static partial class; generator bind key theo member/type/schema. Owner tự áp khi ready. Reset Debug preferences chỉ xóa keys của Debug; không đọc/xóa save game. Menu/Capture không lưu qua phiên chạy.

`DebugToolsSdk.Open/Close/IsOpen`, `SetCaptureMode/IsCapturing/CaptureReady`, `StatsVisible`, `StateChanged`, `ResetBubblePosition` là API non-Final. CaptureReady chỉ true sau khi visuals rời và picking tắt. Game tự gate polling/pause; gesture không giả consume InputAction của game.

Console trong menu có severity/search/collapse/details/clear/copy/export ra persistentDataPath, kèm build info/dropped count. Collector hữu hạn, thread-safe; clear chỉ xóa buffer của pack. Export không gửi mạng và không tự lọc secret. Stats HUD đứng ngoài menu; recorder chỉ chạy khi HUD hiện, Dispose khi tắt/Capture.

[Về README](../../README.md)
