# Tools and declarations

Keep developer tools in a separate assembly that references `RiseOn.Debug.Tools`. Set its two define constraints to `ODIN_INSPECTOR_4_1` and `UNITY_EDITOR || DEBUG_TOOLS`. The generator calls private members through a static partial class. Keep tool code out of production assemblies.

After adding or changing declarations, click **Apply flags and tools** and build through `DebugBuild.BuildPlayer`. The build keeps generated registration methods even if a scene has no reference to the package. You do not need to add an assembly attribute or reference a command class from gameplay. Rebuild the Player to pick up this change.

The pin, controller and grid open **Pinned**, **Game** and **Others**. Game holds the groups and rows authored in Debug settings. Others groups unplaced commands by category. The document and information icons on the right open **Logs** and **Info**. Tools contribute commands to these fixed tabs. Each command tab remembers its own filter while the menu is alive.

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

## Actions and options

Start each label with a verb. Leave the package name out of the label. **Apply flags and tools** records the category for each unplaced tool in **Others**. Unless you set `Category` explicitly, package tools use their package display name without the RiseOn prefix and game tools use **Game**. The assembly and member key identify the tool.

- Actions can return `void`, `DebugResult`, `Task` or `Task<DebugResult>`. Use zero or more parameters of type `bool`, `int`, `float`, `string` or enum.
- Options use the same value types. A read-only property displays a label. Use Odin’s `PropertyRange` for a numeric range.
- Use `DebugParameter(Choices = nameof(Provider))` for a parameter with a list of values. Return an `IReadOnlyList<DebugChoice<T>>` with unique, descriptive labels.
- Enter a value and press the action button, Return or the mobile keyboard’s Done key to submit the form. Commands with confirmation still require a separate confirmation. Back cancels keyboard editing.
- An integer requests a numeric keypad by default. Use `[DebugParameter(Input = DebugInputKind.Integer)] int delta` for signed input or `[DebugParameter(Input = DebugInputKind.Decimal)] float scale` for a decimal keypad. The platform determines which keys appear.
- Use `[DebugParameter(Input = DebugInputKind.Digits)] string code` for a digits-only identifier that keeps leading zeros. The same setting works on writable options, for example `[DebugOption("Test code", Input = DebugInputKind.Digits)]`. A dropdown, slider, toggle or read-only option has no keyboard setting.
- Avoid overloaded methods, generic methods, instance members, indexers and object graphs.

Set `Availability = nameof(Ready)` to check a tool before reading its value or running it. The callback must be a parameterless static method that returns a `DebugResult`. Give an explanation when a tool is unavailable. An asynchronous action keeps its member key while the view changes. Exceptions and cancellation show a failure. There is no automatic timeout, retry or replay at startup.

## Custom views and preferences

A custom factory returns a `VisualElement`. Release subscriptions and other resources on `DetachFromPanelEvent`. Losing availability detaches the view. Pinning and unpinning recreate custom views, so keep any state you need outside the element. The Edit Mode preview does not call custom factories, accessors, actions or choice providers. Check custom content in Play Mode.

Pin a tool to reach it from **Pinned**. Debug keeps the form inputs and action identity across tab changes. Renaming a group keeps its ID. Renaming a member can leave an orphaned placement. Reattach it in Project Settings. Device preferences never edit the project layout.

Declare `DebugPreference<T>` as a static field with a default value inside a static partial class. Use the same scalar types as options. Debug scopes preferences to the app and build type, and uses member and schema identifiers for tool values. **Reset Debug preferences** clears Debug keys and refreshes the menu, including pinned tools and saved form values. It leaves game saves intact. Menu visibility, capture mode and action results do not persist between sessions.

## Startup and hidden menu cost

`DebugToolsSdk.Prewarm()` builds the runtime command tree, including custom factories and initial availability checks. The invisible, disabled layout coroutine waits for at most eight frames, then prepares retained icon geometry. This bounds only that coroutine: each attached runtime cell keeps its existing 250 ms availability refresh while the menu is closed or hidden. Availability changes can detach and recreate custom content. Include factory work, availability callbacks and recreation in startup and hidden-menu cost measurements. Prewarm does not invoke command bodies, and the Edit Mode preview remains separate. First-open readiness and disabled controls keep their existing behavior.

## Debug overlay

Open **Project Settings → RiseOn → Debug → Overlay**. Set **Bubble Anchor** and **Bubble Offset** independently of **Stats Anchor** and **Stats Offset**. Choose **Apply flags and tools** to save the settings.

| Element | New project anchor | Offset in UI units |
| --- | --- | --- |
| Debug button | Middle Left | (6, 0) |
| Statistics | Top Right | (4, 4) |

Offsets are measured from the selected safe-area edges. A centered axis remains centered. Updating the package preserves existing settings.

Tap the bug to open tools. Select **×** to close the menu and dismiss its keyboard. On Android, Back first dismisses the keyboard or an open dropdown. Press Back again to close the menu. The rounded 34 × 34 button accepts touches inside its outline. Drag it to move it and release to save the relative position for the next session. Cancelling a drag restores the previous position. **Info → Reset bubble position** restores the project anchor.

When Performance is enabled, use **Info → Stats HUD** to show or hide statistics. Touches pass through to the game. FPS uses unscaled time over the latest update interval. The first line pairs FPS with 1% Low, the frame rate over the slowest 1% of up to 600 recent frames. 1% Low shows a dash until 100 frames have elapsed. The second line shows only Memory, Unity’s used memory in MiB. It shows **N/A** until a valid reading arrives. For process RSS, use a platform profiler.

## Capture and console

In non-Final builds, use `DebugToolsSdk.Open()`, `Close()`, `IsOpen`, `SetCaptureMode(bool capturing)`, `IsCapturing`, `CaptureReady`, `StatsVisible`, `StateChanged` and `ResetBubblePosition()`. Wait for `CaptureReady` before capturing. Gate gameplay input or pause in game code as needed. The restore gesture does not consume Input Actions.

Marketing starts in Capture when Commands, Console and Performance are all off. The overlay is hidden before it joins the panel. No gesture can reveal it during startup Capture. To restore tools deliberately, call `DebugToolsSdk.Open()` or `DebugToolsSdk.SetCaptureMode(false)` after the host is ready. After starting Capture from **Info**, tap three times in the top-left 80 × 80 UI units to restore the tools. By default, leave at most 0.75 seconds between taps. Adjust these gesture settings in **Overlay**. This changes neither the build classification nor the compiled tool assemblies. Tester and Marketing with any feature enabled keep their normal startup behavior.

Search the message or stack trace. On Android, Back dismisses the keyboard and keeps the current filter. Clear the search text to show all matching severities. Tap a severity count to filter, then tap again to show all. The stack button groups identical messages and shows their repeat count. Select a row to inspect its trace and pause scrolling. The down arrow follows new entries. Use the bottom actions to clear the buffer, copy details or export logs to `Application.persistentDataPath`. Select **Copy path** after export to copy the local file path. Export includes build information and dropped-message counts. It stays on the device. Review exported logs for sensitive information before sharing them. Clearing the console affects only the bounded Debug buffer.

[Package overview](../../README.md)
