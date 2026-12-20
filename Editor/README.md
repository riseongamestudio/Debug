# Authoring and build requests

Open Project Settings > RiseOn > Debug. Without a settings asset, the page shows actionable setup only. Create Debug settings records Undo; Create and Undo refresh the complete surface. Blocking issues come first, followed by the current generation status and a directly accessible Play type. IMGUI and UI Toolkit share the same content gutter.

Apply flags and tools generates every build type and saves tool settings. Applied, waiting for compilation and unapplied remain distinct. Advanced details contains Revert authoring edits, Generated input, CLI guidance and trial defaults. Leaving with edits offers Apply flags and tools, Discard authoring edits and Cancel through the shared choice window. Cancel or closing the choice retains unapplied edits. A pending choice cannot mutate a destroyed, replaced or subsequently edited settings object. Discard and Revert restore authoring only; refactored scripts stay as edited.

Settings and layout live in Assets/RiseOn/Debug/Editor/Resources and are excluded from the Player. General compiler input lives in Assets/RiseOn/Debug/Generated. Commit these project inputs. Play selection and its ignored local input live in UserSettings.

Stop Play before changing Play type and wait for compilation. Player requests choose their own type; CLI defaults to Final. The shared build choice offers Final, Tester, Marketing and Cancel, remembers no selection and queues the existing adapter only after an explicit type selection. The adapter freezes type/target/config/options, adds request-local definitions and calls BuildPipeline once without changing PlayerSettings or BuildProfile. Final injects no host; non-Final injects into the initial scene and retains the host across scenes. AssetBundle/content-only builds inject nothing.

Menu authoring is separate from the runtime preview. Select a tab, group or row in **Structure** to edit it. Use the clipboard icon to copy its stable ID. Names commit through a delayed field. Only the selected item exposes order/add/remove actions; the hierarchy and inspector stack at narrow widths. Drag hierarchy entries to reorder within their parent or use the selected item's arrows. Empty tabs and groups remain editable.

Search the catalog and drag a declaration onto a hierarchy tab/group/row or preview cell. Dropping on a tab/group creates its first row if needed. Drop on a cell to place before it; drop on a row to append. One declaration has one curated placement. Drop onto Others to remove placement; Others sorts by category/label/key. Populated-container removal lists affected groups, rows, declarations, remembered sources and orphan keys in scrollable disclosure rows before Remove and Cancel. Hover over a name to see the full key. Cancel or Escape keeps the asset unchanged. Confirming a removal records one Undo. Empty containers remove directly. Preview rows contain no injected editing controls. Viewport, orientation and four safe insets affect preview only. The preview uses the runtime renderer and follows the Editor appearance. In a narrow window it moves below the authoring controls. Check pointer input and device safe areas in a Player.

Add flags with the shared section add button. Removal discloses component/code usages. Apply flags and tools stays disabled while a deleted flag is still in use. Issue actions open the relevant section and request the invalid field. Menu issues go to authoring; asset-location issues select the offending tool asset. Imported state is never silently repaired. Flag identity remains compiler-owned. Apply flags and tools assigns IDs to new flags.

Reattach maps an orphan's saved position to an unplaced declaration. Remove orphan confirms removal of that placement. Authoring mutations use Undo and deferred persistence. Layout reattachment is independent of code rename. Preview renames before selecting Apply flags and tools. Refactor verifies the settings hash and caller bytes, refreshes the second symbol plan after the first write and rejects stale previews. Apply flags and tools leaves scripts unchanged. Revert does not undo Refactor.

Debug validates its configuration, arguments, symbols, assets, proposition trees and deleted usages. SDK owners verify installation; the game owns distribution, signing and uploads. Debug does not write CI stamps or inspect Final payloads.

## Headless Core AI CLI

The `debug` issue provider registers three typed actions with an empty JSON object (`{}`) input schema:

```text
debug.settings.create
debug.catalog.preview
debug.catalog.apply
```

| Operation | Behavior |
| --- | --- |
| Settings creation | Creates the authored settings asset through `DebugProjectSettings.Create`; existing project settings return `noOp`. |
| Catalog preview | Lists the output paths that **Apply flags and tools** would generate. Executing the preview action stays read-only. |
| Catalog generation | Executes **Apply flags and tools** through the production `DebugCompiler` entry point, then saves the settings asset. |

Use Core action discovery and its preview/execute transaction. Mutation actions require a request ID and the reviewed revision. Input fields such as `force` are rejected. Plans bind unsaved settings and referenced panel/style/theme edits, the current generated command declarations, Play selection, output bytes, metadata and the local authoring checkpoint. A changed revision or modified output list returns `stalePlan` before writing. Review a fresh preview after editing.

Preview uses a temporary settings copy; it never allocates IDs on the authored asset, remembers commands on that asset, selects objects or opens settings/progress/confirmation UI. Generation lists the settings asset, shared/local compiler inputs, local ignore file, authoring snapshot, any new panel/theme and imported Unity metadata. Asset serialization has no predicted after-hash; execution reads back hashes after the production compiler finishes. An unchanged valid setup returns `noOp` without writing the snapshot or requesting compilation. Creation does not require compilation; a changed catalog does.

Stop Play before mutation. Existing flag renames/removals require the production refactor workflow before the headless catalog actions; they are refused before interactive caller analysis. Duplicate settings owners and occupied creation paths are rejected. The CLI does not rewrite caller scripts or discard authored edits.

[About README](../README.md)
