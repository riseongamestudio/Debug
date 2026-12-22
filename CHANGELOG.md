# Change history

## [5.2.0] - 2026-12-23

- Require `com.riseon.proposition` 4.0.5: 4.0.4 did not compile for Android and iOS when only `ODIN_INSPECTOR_4_1` is defined there.
- An incomplete setup no longer stops Play Mode: it logs a warning that names the settings page. Player builds still fail.
## [5.1.0] - 2026-12-22

- Use fixed icon tabs for Pinned, Game and Others, with Logs and Info on the right. Place search below the tabs and remember each filter independently. Remove the reserved Stats margin.
- Store groups directly under the Game layout. Reapply the authored groups and rows in Project Settings when updating a project with custom tabs.
- Choose Auto or up to four button columns per row. Show one-parameter commands on a single row with the action and pin.
- Submit the focused command with the keyboard Done key or its action button and dismiss the keyboard. Keep confirmation and availability checks.
- Choose the mobile keyboard from the value type or set Input on DebugParameter and DebugOption.

## [5.0.20] - 2026-12-21

- Keep tool searches and option editors visible above the mobile keyboard. Preserve live filters on Back and stop polling from replacing text during editing.
- Dismiss the Debug keyboard when closing the menu. Hide the visibility button while the sheet is open and explain how to leave Capture.
- Reset cached pins and forms with Debug preferences. Keep the Stats HUD switch in sync with SDK changes.
- Protect slider labels and log rows on short screens. Show one empty message for filtered logs and let testers copy the exported file path.

## [5.0.19] - 2026-12-21

- Keep the live log filter when Android Back dismisses the keyboard, including when the search was cleared.
- Use the log search field as the single input and dismiss the keyboard when finishing a search.

## [5.0.18] - 2026-12-21

- Keep Log search and its Done button above the software keyboard. Preserve the full-width results, filter and selected details when the keyboard resizes or closes.
- Apply the remaining keyboard overlap to the menu only. HUD samples and visibility changes update only the overlay.

## [5.0.17] - 2026-12-20

- Require Core 8.0.21 so serialized CLI previews preserve unknown file hashes during Apply.

## [5.0.16] - 2026-12-20

- Add typed, headless settings creation and command catalog preview/generation actions through the official Core AI CLI.
- Reject stale authoring, command declarations, local checkpoint/output edits and modified plans before writes; unchanged inputs return noOp.
- Keep flag renames/removals in the production refactor workflow and preserve noninteractive settings creation and compiler generation.

## [5.0.15] - 2026-12-20

- Publish the Unity 6.7 Debug package with the corrected immutable release
  metadata and UPM tooling pin.
- Consume the served Core 8.0.19 and Serialization 5.0.13 dependency closure.
- Keep the two-line performance HUD contract: FPS and rolling 1% Low on the
  first line, Memory in MiB or `N/A` on the second line, with readable light
  and dark theme composition.
- Keep the typed CLI/build validation, cache invalidation, and
  `ODIN_INSPECTOR_4_1` assembly gates from `origin/main`.

## [5.0.8] - 2026-12-18

- Update the package Odin Inspector gate to `ODIN_INSPECTOR_4_1` for Unity 6000.7.

## [5.0.7] - 2026-12-18

### Fixed

- Consume Proposition 4.0.4, which restores the read-only `PropositionSO.Proposition`
  accessor required by Debug settings translation.

## [5.0.6] - 2026-12-18

- Keep the Input System as a consumer project dependency instead of requesting the unavailable `6.7.0` registry entry; runtime Input System APIs remain unchanged.

## [5.0.5] - 2026-12-18

- Update release metadata after the 5.0.4 tag was frozen before changelog finalization.

Changes to `com.riseon.debug` according to [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and [Semantic Versioning](https://semver.org/).

## [5.0.4] - 2026-12-18

- Update Proposition dependency to 4.0.2.


## [5.0.2] - 2026-12-17

- Unity 6000.7 dependency closure update.


## [5.0.1] - 2026-12-17


- Contribute Debug status and settings navigation to the RiseOn settings overview.

- **Breaking:** Unity 6000.7.0f1 is now the minimum supported Editor version.

## [5.0.0] - 2026-12-17

- **Breaking:** Unity 6000.7.0f1 is now the minimum supported Editor version.
- Update to Core 8.0.0, Proposition 4.0.0 and Serialization 5.0.0.

## [4.0.0] - 2026-12-16

### Changed

- Migration for `com.riseon.debug@4.0.0`: the package ID remains `com.riseon.debug`. Use namespace `RiseOn.Debug` and `DebugSdk`. Update assembly references and singular RiseOn settings/resource paths together. No compatibility aliases are provided.

### Added

- Read-only AI inspection reports settings issues with private diagnostics projected to safe public subjects.

### Fixed

- Keep the statistics HUD on two lines, hide it until a complete sample, and support light-theme controls and the global UI visibility toggle.
- Prepare hidden menu layout and retain icon geometry before the first open; invalidate geometry when shape or theme color changes.
- Preserve a paused console viewport across retained log eviction, pause Follow on scrollbar and keyboard input, and keep export status separate from dropped-log status.
- Recognize generated registration initializers from UnityEngine.ScriptingModule as well as UnityEngine.CoreModule for Unity 6.7 managed stripping.

## [3.2.1] - 2026-12-14

- Improve statistics readability over bright or busy game backgrounds with a subtle transparent surface, white text, a dark outline and a small shadow in both light and dark themes.

## [3.2.0] - 2026-12-14

- Drag the Debug button with touch or mouse. A fast release commits the final position. Cancelling a drag restores the previous position.
- New configurations place the button at the middle left and statistics at the top right of the safe area. Existing projects keep their configured anchors and offsets.
- The compact statistics display shows FPS and memory. Touches pass through it to the game.
- The menu uses vector icons for closing, pinning, navigation and console actions. The active tab stays visible on narrow screens.
- Project Settings groups validation issues and previews the layout. Apply and Discard check for changes to the settings object while a choice is pending.
- Build and Build And Run share a build type picker. Each selection applies to one request.

## [3.1.2] - 2026-12-13

- Keep generated Debug registrations from unreferenced package assemblies in stripped Tester and Marketing players. Final builds continue to exclude tool declarations.

## [3.1.1] - 2026-12-13

- Marketing builds with Commands, Console and Performance disabled start with the Debug interface hidden before the first frame. The restore gesture stays inactive until the game calls `DebugToolsSdk.Open()` or `DebugToolsSdk.SetCaptureMode(false)`. Tester and other Marketing profiles retain their existing behavior.

## [3.1.0] - 2026-12-12

- Added the read-only Editor `DebugBuild.CurrentType` property for the active request, defaulting to Final outside a request. It does not change Player build types or introduce persistent overrides.

## [3.0.3] - 2026-12-11

- Generators registering debug actions and options no longer automatically insert the assembly attribute linker, avoiding duplicates when multiple RiseOn generators run in the same assembly.
- Consumers do not need to declare `AlwaysLinkAssembly`; remove any temporary consumer declaration after upgrading to this version.

## [3.0.2] - 2026-12-09

- Dev installed Serializables at least 3.0.1 and tested with currently used collections.

## [3.0.1] - 2026-12-07

### Change

- The integrated dev installs `com.riseon.utils` at least 5.1.3 to rename in settings (Preview/Refactor/Undo via CodeRename) to run the analysis process using GC workstation, without exceeding the 60 second limit on the first run.

- The tester runs the PlayMode input fixture using the public Camera.Render and GameView; assertion still checks actual mouse and triple-tap operations via the Input System.

- Dev installs Serializables at least 3.0.0 and Propositions at least 2.1.1 from RiseOn registry; The dev flags uses and tools with the same dependency graph checked with the team's packs.

## [3.0.0] - 2026-12-06

### Fix

- Developers upgrading from a configuration that has already applied flags and tools with the old version must click **Apply flags and tools** once after upgrading; The settings page and the error before Play/build state that category data needs to be regenerated for the Player.
- Maintainers use common operation contracts for buttons, confirmations, undos, and notifications; generator checks checks the entire source string and README, along with CHANGELOG [Unreleased].
- The developer uses the Debug group of the owned assembly via the official PackageInfo.FindForAssembly API in the Editor; generator does not read Library or scan asmdef. Dev click Apply flags and tools to save the category of all Others into the Player configuration; build blocks when the catalog has not yet applied. Apply flags and tools. The package author declares a valid displayName in the owner's package.json.
- Devs leaving the page are only asked to Apply flags and tools/Discard when authoring has changed during the current opening; Undo the state when opening the page to remove the question.
- Dev reads the same Apply flags and tools label in status, button, confirmation and error messages; Drag the group/row with the center label, Drag row before the sort buttons.
- The maintainer runs the test category without keeping the test registration in the catalog of subsequent tests.

### Change

- Dev installs Utils 5.1.1, Serializables 2.3.1 and Propositions 2.1.0 from RiseOn registry.
- Dev reads the Others group according to the displayName package, removing the RiseOn prefix; Game code uses the Game or Category group on the attribute. Captions begin with a verb, do not repeat the group name.
- The generator/custom registration author passes additional category in the last parameter DebugCatalog.RegisterGenerated (null so that the Editor determines that the source is the owned assembly name) and rebuilds the generator. Source assembly/member key holds identity; package containing a separate analyzer must be recompiled according to the new signature.
- Dev selects Apply flags and tools / Revert authoring edits and Apply flags and tools/Discard when leaving the page; Source refactor uses separate source control.
- Dev moves DebugSettings.asset and .meta to Assets/RiseOn/Debug/Editor/Resources and compiler input to Assets/RiseOn/Debug/Generated before Apply flags and tools. Machine-specific Input Play is Generated/Local. The tool does not automatically convert old assets.
- Dev arranges tabs/groups/rows using Utils' common SDF icon; Drag from the Drag tab/group/row label.
- Tester scrolls Others to read the full caption and form; Widget keeps content height when accompanied by Pin button.
- The tester opens the menu with a vector terminal icon in a bubble, according to the theme and regardless of the glyph font.

## [2.0.0] - 2026-12-05

### Phát hành

- Dev installs Utils 5.0.0, Serializables 2.3.0 and Propositions 2.1.0 from RiseOn registry.

### Change

- Dev/tester sees menus, console, controls, bubbles and HUD according to light/dark of Editor, Android/iOS and Windows Player; The theme changes right in the open overlay, keeping the state. Other players keep the interface dark.
- Developers adjust content using the builder/attributes menu and sorting order in settings (default 25000, dev range 20000–29999). Debug is a non-Final tool so there is no View Prefab; Settings page removes Panel/USS picker. Apply preserves the saved Panel/USS references.
- The installer receives the Android JNI dependency module to read Configuration.uiMode.

### Fix

- Dev/tester turns on Capture or closes menu while open Severity/typed choices: dropdown is closed before CaptureReady says ready, leaving no UI to receive input; The host also closes the dropdown when paused or canceled.
- The dev/tester sees the dropdown's surface, text, hover, and check marks according to light/dark while opening and reopening; The theme only applies to Debug's own panel.
- Devs installing Git/local receive dependency Propositions 2.1.0 instructions according to the correct version/registry with package.json; override file only: when actively developing local dependencies.

### Upgrade

- The upgraded developer keeps the settings and then clicks Apply: the saved Panel/USS references are still kept. The Debug page no longer has a picker to assign a new Panel/USS; New projects use the default interface. Menu builder, anchors, offsets, budget logs, gestures and sorting order are still adjustable. No need to change SDK code/declarations or create an EventSystem. Version 2.0.0 uses major to remove the Panel/USS picker.

## [1.0.0] - 2026-12-04

### More

- Final/Tester/Marketing build type, selected according to request, CLI parser and separate adapter; Editor Play selection for your device.
- Contract/flags/component kept at Final; Propositions authoring and CodeRename keys by symbol.
- Source generator ships DLL for private static typed declarations: actions/forms/options/custom VisualElement and preferences.
- Shell UI Toolkit, menu builder project layout, automatic Others, one placement, orphans, pins/collapse.
- Console buffer finite/viewer in menu; FPS/frame interval/memory HUD; safe area, bubble 9 anchors, Capture/recovery.
- EditMode/PlayMode/generator checks and entry points batchmode on copy.

### Fix

- Keep the key and action results according to the stable member key when availability rebuilds the view; failure/cancellation only unlocks after the Task ends.
- Call back the custom factory after Pin/Unpin has been detach; The owner holds the state that needs to be persisted outside the view and disposes of each content when detach.
- Drop-before and row are correct in both directions; Delete the container with the affected list confirmation content and keep an Undo.
- Debug flags use SectionRows with + in bar, × in row and confirm component/code usages before deleting.
- Fade tab unscaled, locks picking in transition, handles sequential picking; preview UITK repaints itself without calling gameplay callbacks.
- Helpers are separate functions that use static local functions in the owner function.

### Phát hành

- Use Propositions 2.1.0 containing read-only accessors; RiseOn dependencies are taken according to the released version from the registry.
