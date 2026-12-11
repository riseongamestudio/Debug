# Authoring and build requests

Dev uses Project Settings > RiseOn > Debug in this order: errors/status/Apply flags and tools/Revert authoring edits, Editor Play, flags, Menu builder, Tools, Overlay. Open a read-only page; Create Debug settings or Apply flags and tools is an explicit write operation. Dev keeps authoring at Assets/RiseOn/Debug/Editor/Resources to remove from Player, compiler input at Assets/RiseOn/Debug/Generated. Dev selects Apply flags and tools or Discard authoring edits when leaving the page with changes. Settings/project layout and general compiler input are in Assets and are committed; Play selection is located in UserSettings, local input has .gitignore.

Dev stops Play, changes Play type and waits for compilation. Native/custom Player request does not read that selection. Adapter locks type/target/config/options, adds extra definitions for the correct request, then calls BuildPipeline once; leave PlayerSettings/BuildProfile unchanged. Final does not inject hosts; non-Final injected into the initial scene build, the host lives through the scene. AssetBundle/content-only does not inject.

In the Menu builder, the left catalog is only for searching/drag; The preview on the right uses the same renderer. Dev creates tab/group/row, renames with delayed field, uses grip/arrow to order, drags elements to row/cell to combine/order. Drop onto cell places the element before the target cell in both dimensions. Scrolling to Others only removes placement. Delete the tab/group/row with content that needs to be confirmed in the sublist and return elements to Others; Cancel holds the asset, confirm recording an Undo. Each element has a placement; Others arrange themselves in category/label/key and at the bottom of the menu. Preview has viewport/orientation/safe insets; Check the Play and device to evaluate the actual input/keyboard.

Dev adds flags using the add button on the Debug flags bar, edits each row and uses the delete button to delete. Confirm deletion of component/code usages list; Apply flags and tools block when usages of the cleared flag still exist.

Dev processes the orphan according to the old key, selects the new declaration and then Reattach or Remove; Undo keeps the layout changes. Preview renames of flags are separate from the reattach layout. Refactor only fixes the code in the preview that is still valid; Apply flags and tools do not automatically fix the code. Revert authoring edits do not undo refactored code.

Validator only checks Debug configuration/arguments/symbols/assets/tree/usage. SDK owner self-checks SDK installation, game decides the recipe and distribution pipeline. Debug does not write CI stamp, does not scan Final payload and does not manage signing/upload.

[About README](../README.md)
