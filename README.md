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

- Unity 6000.7.0f1.
- Licensed [Odin Inspector](https://odininspector.com).
- `com.riseon.core` 8.0.0, `com.riseon.proposition` 4.0.0, `com.riseon.serialization` 5.0.0, Input System (installed by the consumer project), LitMotion 2.0.2, and the Unity modules listed in `package.json`.

## Installation

<!-- riseon:self-install -->
```json
{"dependencies":{"com.riseon.debug": "5.0.6"}}
```
<!-- /riseon:self-install -->

Git: `https://github.com/riseongamestudio/Debug.git`  
Local: `"com.riseon.debug": "5.0.6"`.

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


Local package folder: `Packages/com.riseon.debug` or a local package checkout containing this package folder.

Dependency installation sources: com.riseon.core, com.riseon.proposition, com.riseon.serialization, com.unity.nuget.mono-cecil, com.unity.inputsystem, com.unity.modules.uielements, com.unity.modules.jsonserialize, com.annulusgames.lit-motion and com.unity.modules.androidjni are declared in package.json and resolved from their configured registries or Unity built-ins.

Git: https://github.com/riseongamestudio/Debug.git
Local: file:../Debug

Git: https://github.com/riseongamestudio/Debug.git
Local: file:../Debug

