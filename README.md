# RiseOn Debug

Dev uses `com.riseon.debug` to select Player type, declare compile-time flag and build tool menu using attribute. Final holds API type build/flags/component; Tester and Marketing have their own UI Toolkit menu, menu console, and HUD stats.

Dev installs the package from the RiseOn registry according to the configuration below.

## Table of contents

- [Request](#request)
- [Settings](#installation)
- [Overview](#overview)
- [Quick Guide](#quick-guide)
- [Ingredients](#ingredients)
- [Change history](#change-history)
- [License](#license)

## Request

| Depends | Version | How to have | Used for |
|---|---|---|---|
| Unity | 6000.3 | Unity Hub | Dev runs Editor/Player and UI Toolkit |
| Odin Inspector | Licensed version | Install from Asset Store | Dev edits Settings, Propositions tree and numeric range; every RiseOn assembly needs Odin |
| com.riseon.utils | 6.1.3 | Self-installed according to package.json, registry RiseOn | Dev Settings usesSection, selection, Undo/save and CodeRename |
| com.riseon.propositions | 2.1.1 | Self-installed according to package.json, registry RiseOn | Dev declares the flag tree when authoring and read-only accessors |
| com.riseon.serializables | 3.0.1 | Self-installed according to package.json, registry RiseOn | Dev chooses the type with policy |
| com.unity.inputsystem | 1.19.0 | Self-install according to package.json, Unity Registry | Tester uses gesture to restore overlay |
| com.unity.modules.uielements | 1.0.0 | Unity's available modules | Tester opens menu |
| com.unity.modules.androidjni | 1.0.0 | Unity's available modules | Tester uses light/dark theme Android |
| com.unity.modules.jsonserialize | 1.0.0 | Unity's available modules | Dev saves settings/prefs with type |
| com.annulusgames.lit-motion | 2.0.2 | Self-install according to package.json, OpenUPM | Testers use animation according to unscaled time |

â€œSelf-installedâ€ means Package Manager retrieves dependencies according to the manifest, even when installing using Git URL. Odin has a separately installed license; Without Odin, only diagnostic Requirements remain.

## Setting

Dev uses local clone with `"com.riseon.debug": "file:D:/Unity/Projects/Debug"`, changing the path to his clone. RiseOn dependencies in package.json are taken by version from the registry, including Propositions 2.1.1; dev added the scoped registry below for both local/Git installation. When simultaneously developing a dependency, the dev can proactively override that dependency using `file:` in the test project's manifest.

Dev uses the following registry configuration:

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.annulusgames"] }
  ],
  "dependencies": { "com.riseon.debug": "3.0.3" }
}
```
<!-- /riseon:self-install -->

Git URL: `https://github.com/riseongamestudio/Debug.git`. Package Manager retrieves dependencies by version in package.json from the registry as above, including Utils 5.1.1, Serializables 3.0.0 and Propositions 2.1.1; dev install Odin separately.

## Overview

`Final=0`, `Tester=1`, `Marketing=2` are three fixed semantics. Dev reads `DebugSdk.BuildType`, `DebugSdk.IsEnabled(DebugFeature.Console)` and `DebugFlags.<Key>` before Boot/Awake. Game/pack has SDK policy, save, camera and command meaning.

Dev configured at **Project Settings > RiseOn > Debug**. Opening a page does not create assets. **Create Debug settings**, then **Apply flags and tools** to create configuration and compiler input. Apply flags and tools generates flags for all three types, does not edit callers. Changes have not been made. Apply flags and tools block Play/build.

Editor Play defaults to Tester, saved separately to the device and needs to wait for compilation before changing. Click **Build / Build And Run** to open a selection of three equal types, don't remember the last time. Cancel does not build. Final blocks Development/Script Debugging/Autoconnect Profiler/Deep Profiling.

## Quick Guide

1. Dev installs Odin/dependencies, creates settings then Apply flags and tools.
2. Dev adds key/tree in Debug flags. Leaves **Build type is** combination And/Or/Not/AtLeast/AtMost/True/False; External only uses fully readable trees at build time. Runtime leaf/null/cycle is an error.
3. Dev places declarations in separate assembly referencing `RiseOn.Debug.Tools`, gate `ODIN_INSPECTOR` and `UNITY_EDITOR || DEBUG_TOOLS`. Class must be `static partial`; see [widgets example](Runtime/Tools/README.md).
4. Dev drags elements in Menu builder to arrange tab/group/row. **Others** at the end of the menu always contains a section without placement, grouped by displayName package, remove the RiseOn prefix, search by group/label. Dev sets the caption to start with a verb and does not repeat the group name; The Category attribute overrides the group for game code, defaults to Game when not in a package. The package author declares a valid displayName in the package.json of the package that owns the assembly. The editor uses the PackageInfo.FindForAssembly API to determine the owner; generator does not read Library. Dev click Apply flags and tools after adding declaration or changing displayName to save category of both Others for Player Tester/Marketing. Rename member keeps the old placement in orphan status; Select Reattach or Remove. Ctrl+Z undoes the layout.
5. Tester presses bubble to open; Default HUD stats shown. Marketing has bubbles but the HUD is hidden by default. Capture closes open dropdowns, hides UI Debug and stops stats sampling; Triple tap the upper left corner to restore. The game automatically connects `StateChanged` to gate input/pause as needed.

Custom builder creates options as usual and then calls adapter:

```csharp
var type = RiseOn.Debug.Editor.DebugBuild.ParseArguments(System.Environment.GetCommandLineArgs());
var report = RiseOn.Debug.Editor.DebugBuild.BuildPlayer(options, type);
```

CLI of game entry point receives `-riseonBuildType Final|Tester|Marketing`; Missing argument is Final, wrong/duplicate/missing value is error. Native Unity `-build` does not pass through the adapter: only use Final; non-Final must use `-executeMethod` with the above entry point. Dev does not add Debug symbols to Player Settings/Build Profile.

Rename flags: **Preview renames â†’ view callers â†’ Refactor â†’ Apply flags and tools**. Refactor uses CodeRename according to symbols, only writing valid previews. Dev clicks Revert authoring edits to restore authoring on the computer; Refactored scripts are not undone. When leaving the page with authoring changes in the current opening, the developer selects Apply flags and tools or Discard authoring edits. Only opens to view pending authoring, does not show questions; That change still requires Apply flags and tools before Play/build. The component's ID remains the same when changing the key. Clear the currently used flag that is blocked.

## Ingredient

| Ingredients | Jobs | Details |
|---|---|---|
| Contract/flags | Read build type, const flags, enable/disable objects in Awake; keep at Final | [Runtime](Runtime/README.md) |
| Tools | Widgets, menu/layout, console, stats, Capture/prefs; non-Final | [Tools](Runtime/Tools/README.md) |
| Editor | Apply flags and tools and rename, request adapter and settings/menu builder | [Editor](Editor/README.md) |
| Generator | Included Roslyn DLL; users do not need the .NET SDK | [Contribute](https://github.com/riseongamestudio/Debug/blob/v3.0.0/CONTRIBUTING.md) |

Default overlay **25000**, only accepts **20000â€“29999**; dev edit on the Debug page. Default Bubble Top Right, HUD Top Left, offset 16 UI units. This is the RiseOn option. Test budget: 500 logs, total 1 MiB text including pending, 8 KiB/entry, stats 4 Hz; object overhead is outside the text budget. Gesture 3 tap/0.75 s/80 UI units and fade 150 ms is a test mark, needs to be accepted on the game device.

Dev uses the interface owned by the package: Debug is a non-Final tool so there is no View Prefab or Picker Panel/USS. The menu builder and attributes still configure the content. Saved Panel/USS references are retained via Apply flags and tools.

Dev checks menu theme, console, controls, bubbles and HUD according to Editor skin in Play/preview; Android according to Configuration.uiMode, iOS according to the appearance of Unity view controller, Windows Player according to AppsUseLightTheme. Overlay rechecks every 0.25 seconds unscaled; Changing the theme keeps the current content/state, including the open Severity/typed choices dropdown. Closing the menu also closes the dropdown; reopen the menu keeping the selected value. Players on other platforms keep the existing dark theme.

UI Toolkit works without EventSystem. Debug does not create/edit EventSystem, action map, timeScale or Android Back. Dev handles existing input module errors in his scene. FPS is frame/unscaled time; ms/frame is frame interval. The HUD correctly records the Total Used Memory (MiB/N/A) counter, not the entire process memory.

## Change history

Xem [CHANGELOG.md](CHANGELOG.md).

## License

MIT, xem [LICENSE.md](LICENSE.md).
