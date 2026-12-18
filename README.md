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

- Unity 6000.7.
- Licensed [Odin Inspector](https://odininspector.com).
- `com.riseon.core` 8.0.0, `com.riseon.proposition` 4.0.4, `com.riseon.serialization` 5.0.0, Input System 1.19.0, LitMotion 2.0.2, and the Unity modules listed in `package.json`.

## Dependencies

The package resolves these exact dependencies from the RiseOn and OpenUPM registries. Unity modules are built into the Editor.

| Package | Version | Source |
| --- | --- | --- |
| com.riseon.core | 8.0.0 | RiseOn registry |
| com.riseon.proposition | 4.0.4 | RiseOn registry |
| com.riseon.serialization | 5.0.0 | RiseOn registry |
| com.unity.nuget.mono-cecil | 1.11.6 | Unity registry |
| com.unity.inputsystem | 1.19.0 | Unity registry |
| com.unity.modules.uielements | 1.0.0 | Unity module |
| com.unity.modules.jsonserialize | 1.0.0 | Unity module |
| com.annulusgames.lit-motion | 2.0.2 | OpenUPM |
| com.unity.modules.androidjni | 1.0.0 | Unity module |

## Installation

<!-- riseon:self-install -->
```json
{"dependencies":{"com.riseon.debug":"5.0.8"}}
```
<!-- /riseon:self-install -->

Git: `https://github.com/riseongamestudio/Debug.git`  
Local: `"com.riseon.debug": "file:D:/path/to/Debug"`.

## Overview

`Final`, `Tester`, and `Marketing` are fixed build semantics. `DebugSdk.BuildType`, `DebugSdk.IsEnabled(...)`, and generated `DebugFlags` are available before gameplay initialization. Settings and menu declarations are applied explicitly and remain deterministic across build targets.

For a clean Marketing recording, disable Commands, Console and Performance in the Marketing profile and click **Apply flags and tools**. The overlay stays hidden from the first frame until an explicit request to restore it. Tester keeps its own settings. See [capture controls](Runtime/Tools/README.md).

Drag the bug button away from game controls. To move it back, open **Info** and select **Reset bubble position**. Set the starting position for your project in **Project Settings → RiseOn → Debug → Overlay**, then choose **Apply flags and tools**. See [button and statistics placement](Runtime/Tools/README.md#debug-overlay).

## Quick start

Install dependencies and Odin, create Debug settings, click **Apply flags and tools**, then declare keys and tool widgets from an assembly that references `RiseOn.Debug.Tools`.

Package commands work without a reference from a scene or game script. The Editor uses Mono.Cecil to identify generated registration methods in the managed inputs for the current build. The linker preserves those methods in Tester and Marketing players. You can remove a temporary `AlwaysLinkAssembly` declaration added solely for Debug. Existing declarations remain compatible.

## Components

The child READMEs cover editor settings, runtime policy, declarations, and generated tools.

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

MIT. See [LICENSE.md](LICENSE.md).

## Editor build request

Build validators read `DebugBuild.CurrentType` from `RiseOn.Debug.Editor`. It reports the active BuildPlayer request and defaults to Final when no request is active. The read is not a persistent setting and does not use the Play Mode selection or Development flag.
