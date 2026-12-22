# RiseOn Debug

Build type selection, compile-time flags, and typed developer tools for Unity. Package `com.riseon.debug`, namespace `RiseOn.Debug`.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

| Dependency | Installation | Purpose |
|---|---|---|
| Unity 6000.7.0f1 or newer | Unity Hub | Editor and builds |
| [Odin Inspector](https://odininspector.com) 4.1 | By hand from the Asset Store, before this package | Editor controls; every RiseOn package requires it |
| `com.riseon.core` | Automatic, RiseOn registry | Editor controls |
| `com.riseon.proposition` | Automatic, RiseOn registry | Conditions |
| `com.riseon.serialization` | Automatic, RiseOn registry | Settings types |
| `com.unity.nuget.mono-cecil` | Automatic, Unity registry | Reads and rewrites compiled code |
| `com.unity.inputsystem` | Automatic, Unity registry | Open and close input |
| `com.unity.modules.uielements` | Automatic, built into Unity | Debug menu |
| `com.unity.modules.jsonserialize` | Automatic, built into Unity | JsonUtility |
| `com.annulusgames.lit-motion` | Automatic, OpenUPM registry | Animation |
| `com.unity.modules.androidjni` | Automatic, built into Unity | Android bridge |

## Installation

Install Odin Inspector first. Then add this to `Packages/manifest.json`. Keep the registries and packages the project already has.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.annulusgames"] }
  ],
  "dependencies": {
    "com.riseon.debug": "5.2.0"
  }
}
```
<!-- /riseon:self-install -->

Git: in Package Manager, choose **Add package from git URL** and enter `https://github.com/riseongamestudio/Debug.git`. Keep the registries above: the dependencies come from them.

Local: set the dependency to a `file:` path, `"com.riseon.debug": "file:D:/path/to/Debug"`. Keep the registries above: the dependencies come from them.

## Overview

`Final`, `Tester`, and `Marketing` are fixed build semantics. `DebugSdk.BuildType`, `DebugSdk.IsEnabled(...)`, and generated `DebugFlags` are available before gameplay initialization. Settings and menu declarations are applied explicitly and remain deterministic across build targets.

For a clean Marketing recording, disable Commands, Console and Performance in the Marketing profile and click **Apply flags and tools**. The overlay stays hidden from the first frame until an explicit request to restore it. Tester keeps its own settings. See [capture controls](Runtime/Tools/README.md).

Drag the bug button away from game controls. To move it back, open **Info** and select **Reset bubble position**. Set the starting position for your project in **Project Settings → RiseOn → Debug → Overlay**, then choose **Apply flags and tools**. See [button and statistics placement](Runtime/Tools/README.md#debug-overlay).

## Quick start

Install dependencies and Odin, create Debug settings, click **Apply flags and tools**, then declare keys and tool widgets from an assembly that references `RiseOn.Debug.Tools`.

Package commands work without a reference from a scene or game script. The Editor uses Mono.Cecil to identify generated registration methods in the managed inputs for the current build. The linker preserves those methods in Tester and Marketing players. You can remove a temporary `AlwaysLinkAssembly` declaration added solely for Debug. Existing declarations remain compatible.

```csharp
using RiseOn.Debug;

// In an assembly that references RiseOn.Debug.Tools. The action appears in the debug menu.
internal static partial class GameDebugTools {
    [DebugAction("Log state")]
    private static void LogState() => UnityEngine.Debug.Log("Ready");
}
```

## Components

The child READMEs cover editor settings, runtime policy, declarations, and generated tools.

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

MIT. See [LICENSE.md](LICENSE.md).

## Editor build request

Build validators read `DebugBuild.CurrentType` from `RiseOn.Debug.Editor`. It reports the active BuildPlayer request and defaults to Final when no request is active. The read is not a persistent setting and does not use the Play Mode selection or Development flag.
