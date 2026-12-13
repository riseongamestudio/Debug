# Tools and declarations

Keep developer tools in a separate assembly that references `RiseOn.Debug.Tools`. Set its two define constraints to `ODIN_INSPECTOR` and `UNITY_EDITOR || DEBUG_TOOLS`. The generator calls private members through a static partial class. Keep tool code out of production assemblies.

After adding or changing declarations, click **Apply flags and tools** and build through `DebugBuild.BuildPlayer`. The build keeps generated registration methods even if a scene has no reference to the package. You do not need to add an assembly attribute or reference a command class from gameplay. Rebuild the Player to pick up this change.

To check a command on the device, select its configured tab or **Others** for an unplaced command, then search by label or category. Search filters the current view. Clear the filter and expand the matching group before diagnosing a missing command.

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

Dev puts the caption starting with a verb, removes the pack/group name from the caption. Editor finds the package that owns the assembly via the PackageInfo.FindForAssembly API, removing the RiseOn prefix in displayName to group Others; The dev clicks Apply flags and tools to save the category for all elements that have not been placed in the layout; Player only reads categories that have applied flags and tools or categories explicitly on the attribute; The game code defaults to the Game group and can set a separate Category on the attribute. Source assembly and member key are still used for identity and tooltip.

This is a fixture illustrating the declaration shape. The game replaces the command body with the actual outcome. Action supports void/DebugResult/Task/Task <DebugResult> , zero/one/more bool/int/float/string/enum parameters. Option supports those types; just getter to label.  `DebugParameter(Choices = nameof(Provider))` selects the value list for the parameter. Provider returns IReadOnlyList <DebugChoice<T> >, labels must be clear and unique. Does not support overloading, generic/instance/indexer/object graph. Range is Odin PropertyRange on property.

Dev puts `Availability = nameof(Ready)` on attribute; static method without parameters returns `DebugResult` . Pack checks before getter and when clicked; Unavailable reason. Async keeps the stable member key throughout the session, even when availability rebuilds the view; exception/cancellation shows Failed; No timeout/retry or replay action on startup.

Custom factory returns VisualElement; owner unsubscribe/dispose when DetachFromPanelEvent. Menu hides all custom content when Capture; If availability is lost, detach the content so the owner can remove the reference scene. Preview EditMode does not call the owner's factory/getter/setter/action/provider; Real custom content is seen in Play.

Tester pins an element to Pinned keeping the same cell and state according to the member, without duplicating the callback. Custom content is detach/dispose and then call a new factory when Pin/Unpin; The owner holds the state that needs to be passed through remount outside of VisualElement. Form inputs and action keys are independent of the lifetime custom view. Switch the tab to fade unscaled, keep the content paneled and lock picking while leaving the old tab. Collapse, tabs, standardized bubble position in safe area and input form remember app/type/member/schema separately. Project layout only changes from settings. Changing the tab/group label does not change the ID; member rename creates orphan. Form remembers input, not command results.

 `DebugPreference<T>` only contains bool/int/float/string/enum values. Declare static field with default in static partial class; generator bind key according to member/type/schema. Owner applies automatically when ready. Reset Debug preferences only deletes Debug keys; Do not read/delete save games. Menu/Capture does not save across sessions.

 `DebugToolsSdk.Open/Close/IsOpen` , `SetCaptureMode/IsCapturing/CaptureReady` , `StatsVisible` , `StateChanged` , `ResetBubblePosition` are non-Final APIs. CaptureReady is only true after visuals leave and picking turns off. Game automatically gate polling/pause; The gesture does not consume the game's InputAction.

Marketing starts in Capture when Commands, Console and Performance are all off. The overlay is hidden before it joins the panel. No gesture can reveal it during startup Capture. To restore tools deliberately, call `DebugToolsSdk.Open()` or `DebugToolsSdk.SetCaptureMode(false)` after the host is ready. Later manual Capture sessions use the ordinary restore gesture. This changes neither the build classification nor the compiled tool assemblies. Tester and Marketing with any feature enabled keep their normal startup behavior.

Console in the menu has severity/search/collapse/details/clear/copy/export to persistentDataPath, with build info/dropped count. Finite collector, thread-safe; clear just clears the pack buffer. Export does not send to the network and does not automatically filter secrets. Stats HUD stands out from the menu; Recorder only runs when HUD appears, Dispose when off/Capture.

[About README](../../README.md)
