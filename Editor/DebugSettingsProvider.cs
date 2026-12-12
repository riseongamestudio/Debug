using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RiseOn.Utils.Editor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Editor {
    internal static class DebugSettingsProvider {
        internal const string Page = "Project/RiseOn/Debug";
        private static readonly SettingsTree tree = new();
        private static readonly SectionRows flagRows = new();
        private static CodeRename.Plan flagPlan, keyPlan;
        private static string planHash, error;
        private static Dictionary<string, byte[]> planFiles;
        private static VisualElement builder;
        private static string layoutHash, entrySnapshot;
        private static bool reloading, drawn;
        [InitializeOnLoadMethod] private static void WatchReload() { AssemblyReloadEvents.beforeAssemblyReload += () => reloading = true; }
        [MenuItem("RiseOn/Debug")]
        internal static void Open() { SettingsService.OpenProjectSettings(Page); }
        [SettingsProvider]
        private static SettingsProvider Create() {
            return new(Page, SettingsScope.Project) {
                activateHandler = (_, root) => {
                    drawn = false; var settings = DebugProjectSettings.Find(); entrySnapshot = settings == null ? null : EditorJsonUtility.ToJson(settings);
                    var scroll = new ScrollView(); root.Add(scroll);
                    scroll.Add(new IMGUIContainer(DrawTop));
                    scroll.Add(new IMGUIContainer(() => { using var section = new Section("Menu", "Drag declarations into the device preview. Others remains usable on device; one placement per element.", barOnly: true); }));
                    builder = new VisualElement(); builder.style.minHeight = 420; scroll.Add(builder);
                    scroll.Add(new IMGUIContainer(DrawBottom));
                    builder.schedule.Execute(() => {
                        var settings = DebugProjectSettings.Find();
                        var hash = settings == null ? "" : JsonUtility.ToJson(settings.tools.layout) + string.Join("|", DebugCatalog.Elements.Select(e => e.Key));
                        if (hash == layoutHash) return; layoutHash = hash; DrawBuilder(settings);
                    }).Every(150);
                    Undo.undoRedoPerformed += Refresh;
                },
                deactivateHandler = () => { AskOnLeave(); tree.Dispose(); Undo.undoRedoPerformed -= Refresh; builder = null; layoutHash = null; },
                keywords = new[] { "Debug", "Tester", "Marketing", "flags", "cheat", "console", "capture", "build" }
            };

            static void AskOnLeave() {
                var settings = DebugProjectSettings.Find();
                if (!drawn || reloading || settings == null || !DebugCompiler.Changed(settings, entrySnapshot) || DebugCompiler.IsApplied(settings)) return;
                try {
                    if (EditorUtility.DisplayDialog("Unapplied flags and tools", DebugApply.Label + " and regenerate all build types? Discard restores authoring only; refactored scripts stay as edited.", DebugApply.Label, "Discard authoring edits")) DebugCompiler.Apply(settings);
                    else DebugCompiler.Discard(settings, entrySnapshot);
                } catch (Exception exception) { UnityEngine.Debug.LogError("Debug authoring remains unapplied: " + exception.Message); }
                finally { drawn = false; }
            }

            static void DrawTop() {
                using var page = SettingsPage.Begin();
                var settings = DebugProjectSettings.Find();
                drawn = true;
                if (entrySnapshot == null && settings != null) entrySnapshot = EditorJsonUtility.ToJson(settings);
                foreach (var issue in DebugCompiler.Issues(settings)) {
                    EditorGUILayout.HelpBox(issue, MessageType.Error);
                    if (GUILayout.Button("Show Debug settings")) { if (settings != null) EditorGUIUtility.PingObject(settings); }
                }
                if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
                if (settings == null) { if (GUILayout.Button("Create Debug settings")) Run(() => DebugProjectSettings.Create()); return; }
                var applied = DebugCompiler.IsApplied(settings);
                var compiled = applied && DebugCompiled.ConfigHash == settings.Hash() && DebugSdk.BuildType == DebugPlaySettings.instance.selection;
                EditorGUILayout.HelpBox(compiled ? "Applied and compiled. Editor Play: " + DebugSdk.BuildType : applied ? "Applied. Wait for compilation before Play." : DebugCompiler.UnappliedReason(settings), compiled ? MessageType.Info : MessageType.Warning);
                using (new EditorGUILayout.VerticalScope()) {
                    if (GUILayout.Button(DebugApply.Label)) Run(() => { if (EditorUtility.DisplayDialog(DebugApply.Label, "Generate flags for all build types and save tool settings? Scripts are changed only by Refactor.", DebugApply.Label, "Cancel")) DebugCompiler.Apply(settings); });
                    if (File.Exists(DebugCompiler.Snapshot) && GUILayout.Button("Revert authoring edits")) Run(() => { if (EditorUtility.DisplayDialog("Revert authoring edits", "Restore applied flags and tool settings? Refactored scripts stay as edited.", "Revert authoring edits", "Cancel")) DebugCompiler.Revert(settings); });
                    if (File.Exists(DebugCompiler.SharedInput) && GUILayout.Button("Generated input")) AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(DebugCompiler.SharedInput));
                }
                using (var section = Section.Foldout("RiseOn.Debug.Play", "Editor Play", "Saved in UserSettings on this machine. It never selects the Player build type.", onFold: (_, _) => { })) {
                    if (section.Open) {
                        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)) ChoiceFieldUtils.Enum(new GUIContent("Play type", "Wait for compilation before entering Play."), DebugPlaySettings.instance.selection, picked => Run(() => DebugPlaySettings.instance.Select(picked)), false);
                        EditorGUILayout.LabelField("Player", "Build opens a choice; CLI defaults to Final.", Section.CutLabel);
                        EditorGUILayout.SelectableLabel("-riseonBuildType Final|Tester|Marketing", GUILayout.Height(18));
                    }
                }
                var root = tree.Begin(settings);
                using (var section = Section.Foldout("RiseOn.Debug.Flags", "Debug flags", "Keys and compile-time Propositions. Only build type leaves are accepted.", buttons: 1, padded: false, onFold: (open, alt) => { if (alt) Section.SetExpandedRecursively(root.Children["flags"], open); })) {
                    var flags = root.Children["flags"];
                    var resolver = (IOrderedCollectionResolver)flags.ChildResolver;
                    SectionRows.AddButton<int>(section, 0, "flag", null, _ => {
                        var key = "NewFlag"; var suffix = 1;
                        while (settings.flags.Any(flag => flag.key == key)) key = "NewFlag" + suffix++;
                        resolver.QueueAdd(new object[] { new DebugFlag { key = key } });
                    });
                    if (section.Open) {
                        flagRows.Draw(flags.Children.Count, i => flags.Children[i].Draw(null), "No Debug flags", (from, to) => {
                            var flag = settings.flags[from]; resolver.QueueRemoveAt(from); resolver.QueueInsertAt(to, new object[] { flag });
                        }, i => Run(() => {
                            var flag = settings.flags[i];
                            if (EditorUtility.DisplayDialog("Remove Debug flag?", FlagRemovalMessage(flag), "Remove", "Cancel")) resolver.QueueRemoveAt(i);
                        }), "Remove Debug flag");
                        foreach (var flag in settings.flags) {
                            var values = new List<string>();
                            foreach (var type in new[] { DebugBuildType.Final, DebugBuildType.Tester, DebugBuildType.Marketing }) {
                                try { values.Add(type + ": " + DebugFlagCompiler.Translate(flag.condition, type).Result); } catch (Exception) { values.Add(type + ": invalid tree"); }
                            }
                            EditorGUILayout.LabelField(new GUIContent(flag.key, "Stable ID: " + flag.id), new GUIContent(string.Join(" · ", values)), Section.CutLabel);
                        }
                        var renames = DebugCompiler.Renames(settings);
                        if (renames.Count > 0) {
                            EditorGUILayout.HelpBox("Preview renames before " + DebugApply.Label + "; Refactor writes only reviewed callers. Revert restores authoring only.", MessageType.Info);
                            if (GUILayout.Button("Preview renames")) Run(() => {
                                flagPlan = CodeRename.Preview(typeof(DebugFlags), renames);
                                keyPlan = CodeRename.Preview(typeof(DebugFlagKey), renames);
                                planFiles = flagPlan.Paths.Concat(keyPlan.Paths).Distinct().ToDictionary(path => path, File.ReadAllBytes);
                                planHash = settings.Hash();
                            });
                            if (flagPlan != null && keyPlan != null) {
                                EditorGUILayout.LabelField("Callers", string.Join(", ", flagPlan.Paths.Concat(keyPlan.Paths).Distinct()), EditorStyles.wordWrappedLabel);
                                if (GUILayout.Button("Refactor")) Run(() => {
                                    if (planHash != settings.Hash()) throw new InvalidOperationException("Rename preview is stale. Preview again.");
                                    foreach (var file in planFiles) if (!File.Exists(file.Key) || !File.ReadAllBytes(file.Key).SequenceEqual(file.Value)) throw new InvalidOperationException("Rename callers changed: " + file.Key + ". Preview again.");
                                    // Each symbol preview may share a file. Refresh the second only after the first was verified and written.
                                    CodeRename.Apply(flagPlan);
                                    var updatedKeys = CodeRename.Preview(typeof(DebugFlagKey), renames);
                                    if (!updatedKeys.Paths.OrderBy(p => p).SequenceEqual(keyPlan.Paths.OrderBy(p => p))) throw new InvalidOperationException("Key callers changed. Preview again before refactoring keys.");
                                    CodeRename.Apply(updatedKeys); flagPlan = keyPlan = null; AssetDatabase.Refresh();
                                });
                            }
                        }
                        if (GUILayout.Button("Find flag component usages")) Run(() => Selection.objects = DebugFlagUsage.Paths().Select(AssetDatabase.LoadMainAssetAtPath).ToArray());
                    }
                }
                tree.End();

                static string FlagRemovalMessage(DebugFlag flag) {
                    var keys = new HashSet<string> { flag.key };
                    if (File.Exists(DebugCompiler.SharedInput)) {
                        foreach (var fields in File.ReadAllLines(DebugCompiler.SharedInput).Select(line => line.Split('|')).Where(fields => fields.Length is 7 && fields[0] is "F" && fields[1] == flag.id.ToString())) keys.Add(fields[2]);
                    }
                    var paths = flag.id > 0 ? DebugFlagUsage.Paths(new[] { flag.id }).ToList() : new List<string>();
                    foreach (var key in keys.Where(_ => flag.id > 0)) {
                        var rename = new[] { (key, "__DeletedDebugFlag" + flag.id) };
                        paths.AddRange(CodeRename.Preview(typeof(DebugFlags), rename).Paths);
                        paths.AddRange(CodeRename.Preview(typeof(DebugFlagKey), rename).Paths);
                    }
                    return "Remove flag " + flag.key + " (ID " + flag.id + ")?\n" + (paths.Count is 0 ? "No component or code usages found." : "Affected component/code files:\n" + string.Join("\n", paths.Distinct().OrderBy(path => path))) + "\n" + DebugApply.Label + " remains blocked while deleted flag usages exist.";
                }
            }

            static void DrawBottom() {
                var settings = DebugProjectSettings.Find(); if (settings == null) return;
                using var page = SettingsPage.Begin(); var root = tree.Begin(settings);
                using (var section = Section.Foldout("RiseOn.Debug.Tools", "Tools", "Final always excludes tools. Tester/Marketing choices are compilation inputs.", onFold: (open, alt) => { if (!alt) return; Section.SetExpandedRecursively(root.Children["tester"], open); Section.SetExpandedRecursively(root.Children["marketing"], open); })) {
                    if (section.Open) {
                        root.Children["tester"].Draw(); root.Children["marketing"].Draw();
                        var tools = root.Children["tools"];
                        tools.Children["logEntries"].Draw(new GUIContent("Log entries", "RiseOn trial budget: 500, not a vendor recommendation; old entries are dropped."));
                        tools.Children["logTextBytes"].Draw(new GUIContent("Text bytes", "RiseOn trial budget: 1 MiB for UTF-16 text across stored and pending entries; excludes object overhead."));
                        tools.Children["logEntryBytes"].Draw(new GUIContent("Bytes per entry", "Trial limit 8 KiB, message and stack combined; longer entries are clipped."));
                        tools.Children["statsInterval"].Draw(new GUIContent("Stats interval", "Trial sampling at 4 Hz. FPS is frames/unscaled time, interval is not CPU/GPU timing. Device overhead remains to measure."));
                    }
                }
                using (var section = Section.Foldout("RiseOn.Debug.Overlay", "Overlay", "Debug uses one UI Toolkit panel. Bubble/HUD offsets use UI units and all four safe-area edges.", onFold: (open, alt) => { if (alt) Section.SetExpandedRecursively(root.Children["tools"], open); })) {
                    if (section.Open) {
                        var tools = root.Children["tools"];
                        foreach (var name in new[] { "sortingOrder", "bubbleAnchor", "bubbleOffset", "statsAnchor", "statsOffset", "gestureTaps", "gestureInterval", "gestureSize" }) tools.Children[name].Draw();
                        EditorGUILayout.HelpBox("Order 25000 is RiseOn's midpoint of 20000–29999. Anchor offsets 16, gesture 3 taps / 0.75 s / 80 units and 150 ms fades are trial defaults. Dragged position stays until Reset.", MessageType.Info);
                    }
                }
                tree.End();
            }

            static void DrawBuilder(DebugProjectSettings settings) {
                if (settings == null) { builder.Clear(); return; }
                var layout = settings.tools.layout;
                var ownIds = new HashSet<string>(layout.Placed.Concat(layout.tabs.Select(t => t.id)).Concat(layout.tabs.SelectMany(t => t.groups).Select(g => g.id)).Concat(layout.tabs.SelectMany(t => t.groups).SelectMany(g => g.rows).Select(r => r.id)));
                var previous = builder.Query<VisualElement>().ToList().Where(v => ownIds.Contains(v.name) && v.worldBound.width > 0).GroupBy(v => v.name).ToDictionary(g => g.Key, g => g.First().worldBound.position);
                builder.Clear();
                var catalog = DebugCatalog.Elements.OrderBy(e => e.Category).ThenBy(e => e.Label).ThenBy(e => e.Key).ToArray();
                var placed = new HashSet<string>(layout.Placed);
                builder.Add(new Label("New in Others: " + catalog.Count(e => !placed.Contains(e.Key))));
                var toolbar = new VisualElement(); toolbar.style.flexDirection = FlexDirection.Row; toolbar.style.flexWrap = Wrap.Wrap; builder.Add(toolbar);
                toolbar.Add(new Button(() => Edit("Add Debug tab", () => layout.tabs.Add(new DebugTab()))) { text = "Add tab" });
                var width = new SliderInt("Viewport", 280, 800) { value = 360 }; toolbar.Add(width);
                var preview = new VisualElement(); preview.style.minHeight = 420; preview.style.height = 600; preview.style.width = 360; preview.style.maxWidth = Length.Percent(100); preview.AddToClassList("debug-preview"); preview.style.position = Position.Relative;
                if (settings.tools.style != null) preview.styleSheets.Add(settings.tools.style);
                DebugTheme.Apply(preview, EditorGUIUtility.isProSkin);
                preview.schedule.Execute(() => DebugTheme.Apply(preview, EditorGUIUtility.isProSkin)).Every(250);
                width.RegisterValueChangedCallback(e => preview.style.width = e.newValue);
                var safePreview = new VisualElement { pickingMode = PickingMode.Ignore }; safePreview.style.position = Position.Absolute; preview.Add(safePreview);
                var insets = new Vector4Field("Safe insets") { value = new Vector4(0, 24, 0, 16), tooltip = "Preview UI units: left, top, right, bottom. Runtime uses Screen.safeArea." };
                insets.style.minWidth = 240; insets.style.flexGrow = 1; toolbar.Add(insets);
                void SetInsets(Vector4 value) { safePreview.style.left = Mathf.Max(0, value.x); safePreview.style.top = Mathf.Max(0, value.y); safePreview.style.right = Mathf.Max(0, value.z); safePreview.style.bottom = Mathf.Max(0, value.w); }
                insets.RegisterValueChangedCallback(e => SetInsets(e.newValue)); SetInsets(insets.value);
                toolbar.Add(new Button(() => { var landscape = preview.style.height.value.value > width.value; preview.style.height = landscape ? 360 : 600; width.value = landscape ? 640 : 360; }) { text = "Rotate preview" });
                var columns = new VisualElement(); columns.style.flexDirection = FlexDirection.Row; columns.style.flexWrap = Wrap.Wrap; builder.Add(columns);
                var left = new ScrollView(); left.style.minWidth = 130; left.style.flexBasis = 150; left.style.flexGrow = 1; left.style.maxHeight = 600; columns.Add(left);
                var search = new TextField("Catalog"); left.Add(search);
                foreach (var element in catalog) {
                    var item = new Label(element.Category + " / " + (placed.Contains(element.Key) ? "" : "New ") + element.Label + " · " + element.Kind) { tooltip = element.Source + "\n" + element.Key + "\nAvailability: " + (element.AvailabilitySource ?? "Always") }; left.Add(item); DragSource(item, element.Key);
                    search.RegisterValueChangedCallback(e => item.style.display = (element.Label + element.Category).IndexOf(e.newValue, StringComparison.OrdinalIgnoreCase) >= 0 ? DisplayStyle.Flex : DisplayStyle.None);
                }
                columns.Add(preview);
                safePreview.Add(DebugMenu.Render(layout, true, (key, cell) => { DragSource(cell, key); cell.SetEnabled(true); foreach (var control in cell.Children()) control.pickingMode = PickingMode.Ignore; }, id => SessionState.SetString("RiseOn.Debug.PreviewTab", id), SessionState.GetString("RiseOn.Debug.PreviewTab", "others"), () => builder?.MarkDirtyRepaint()));
                var menu = preview.Q("debug-menu"); menu.style.top = 4; menu.style.bottom = 4;
                foreach (var tab in layout.tabs) {
                    var tabView = menu.Q(tab.id);
                    if (tabView == null) continue;
                    var controls = new VisualElement(); controls.style.flexDirection = FlexDirection.Row; controls.style.flexWrap = Wrap.Wrap; tabView.Insert(0, controls);
                    var tabButton = menu.Q<Button>("tab-button:" + tab.id); DragSource(tabButton, tab.id, "Tab");
                    DropTarget(tabButton, id => Edit("Order Debug tabs", () => Reorder(layout.tabs, layout.tabs.First(t => t.id == id), tab)), "Tab");
                    DropTarget(tabButton, key => Edit("Move Debug element to tab", () => { Place(layout, tab, key); SessionState.SetString("RiseOn.Debug.PreviewTab", tab.id); }));
                    var tabGrip = new Label("Drag tab") { tooltip = "Drag onto another tab's controls to reorder tabs." }; controls.Add(tabGrip); DragSource(tabGrip, tab.id, "Tab");
                    DropTarget(controls, id => Edit("Order Debug tabs", () => Reorder(layout.tabs, layout.tabs.First(t => t.id == id), tab)), "Tab");
                    var label = new TextField { value = tab.label, isDelayed = true }; label.style.flexGrow = 1; label.RegisterValueChangedCallback(e => Edit("Rename Debug tab", () => tab.label = e.newValue)); controls.Add(label);
                    controls.Add(OrderButton(() => Edit("Move Debug tab", () => Move(layout.tabs, tab, -1)), SdfIconType.ArrowUp, "Move tab up"));
                    controls.Add(OrderButton(() => Edit("Move Debug tab", () => Move(layout.tabs, tab, 1)), SdfIconType.ArrowDown, "Move tab down"));
                    controls.Add(new Button(() => Edit("Add Debug group", () => tab.groups.Add(new DebugGroup()))) { text = "Add group" });
                    controls.Add(new Button(() => Run(() => RemoveLayout(settings, tab))) { text = "Remove tab", tooltip = "Elements return to Others." });
                    DropTarget(tabView, key => Edit("Place Debug element", () => Place(layout, tab, key)));
                    for (var i = 0; i < tab.groups.Count; ++i) {
                        var group = tab.groups[i];
                        var fold = tabView.Q<Foldout>(group.id); if (fold == null) continue;
                        var groupTools = new VisualElement(); groupTools.style.flexDirection = FlexDirection.Row; groupTools.style.flexWrap = Wrap.Wrap; groupTools.style.alignItems = Align.Center; fold.Insert(0, groupTools);
                        var groupGrip = new Label("Drag group") { tooltip = "Drag within this tab to reorder groups." }; groupTools.Add(groupGrip); DragSource(groupGrip, group.id, "Group");
                        DropTarget(groupTools, id => { var moving = tab.groups.FirstOrDefault(g => g.id == id); if (moving != null) Edit("Order Debug groups", () => Reorder(tab.groups, moving, group)); }, "Group");
                        var groupLabel = new TextField { value = group.label, isDelayed = true }; groupLabel.RegisterValueChangedCallback(e => Edit("Rename Debug group", () => group.label = e.newValue)); groupTools.Add(groupLabel);
                        groupTools.Add(OrderButton(() => Edit("Move Debug group", () => Move(tab.groups, group, -1)), SdfIconType.ArrowUp, "Move group up"));
                        groupTools.Add(OrderButton(() => Edit("Move Debug group", () => Move(tab.groups, group, 1)), SdfIconType.ArrowDown, "Move group down"));
                        groupTools.Add(new Button(() => Edit("Add Debug row", () => group.rows.Add(new DebugRow()))) { text = "Add row" });
                        groupTools.Add(new Button(() => Run(() => RemoveLayout(settings, group))) { text = "Remove group" });
                        foreach (var row in group.rows) {
                            var rowView = fold.Q(row.id); if (rowView == null) continue;
                            rowView.style.minHeight = 40; rowView.style.alignItems = Align.Center;
                            var rowGrip = new Label("Drag row") { tooltip = "Drag within this group to reorder rows." }; rowView.Insert(0, rowGrip); DragSource(rowGrip, row.id, "Row");
                            DropTarget(rowView, id => { var moving = group.rows.FirstOrDefault(r => r.id == id); if (moving != null) Edit("Order Debug rows", () => Reorder(group.rows, moving, row)); }, "Row");
                            rowView.Insert(1, OrderButton(() => Edit("Move Debug row", () => Move(group.rows, row, -1)), SdfIconType.ArrowUp, "Move row up"));
                            rowView.Insert(2, OrderButton(() => Edit("Move Debug row", () => Move(group.rows, row, 1)), SdfIconType.ArrowDown, "Move row down"));
                            rowView.Insert(3, new Button(() => Run(() => RemoveLayout(settings, row))) { text = "Remove row" });
                            DropTarget(rowView, key => Edit("Move Debug element", () => layout.Move(key, row)));
                            foreach (var key in row.elements.ToArray()) {
                                var cell = rowView.Q(key); if (cell == null) continue;
                                DropTarget(cell, moving => Edit("Order Debug element", () => layout.Move(moving, row, row.elements.IndexOf(key))));
                            }
                        }
                    }
                }
                var others = menu.Q("others"); if (others != null) DropTarget(others, key => Edit("Return Debug element to Others", () => layout.Move(key, null)));
                var othersButton = menu.Q<Button>("tab-button:others"); if (othersButton != null) DropTarget(othersButton, key => Edit("Return Debug element to Others", () => { layout.Move(key, null); SessionState.SetString("RiseOn.Debug.PreviewTab", "others"); }));
                var orphans = placed.Where(k => catalog.All(e => e.Key != k)).ToArray();
                foreach (var orphan in orphans) {
                    var old = layout.bindings.FirstOrDefault(b => b.key == orphan);
                    builder.Add(new Label("Orphan: " + (old == null ? orphan : old.label + " · " + old.source + "\n" + orphan)));
                    var choices = catalog.Where(e => !placed.Contains(e.Key)).ToArray(); var selected = 0;
                    if (choices.Length > 0) builder.Add(new IMGUIContainer(() => ChoiceFieldUtils.Value(new GUIContent("Reattach to"), choices.Select((e, i) => (e.Label + " · " + e.Category, i)).ToArray(), selected, value => selected = value)));
                    if (choices.Length > 0) builder.Add(new Button(() => Edit("Reattach Debug element", () => { var row = layout.tabs.SelectMany(t => t.groups).SelectMany(g => g.rows).First(r => r.elements.Contains(orphan)); var index = row.elements.IndexOf(orphan); row.elements.Remove(orphan); layout.Move(choices[selected].Key, row, index); })) { text = "Reattach" });
                    builder.Add(new Button(() => Edit("Remove Debug orphan", () => layout.Move(orphan, null))) { text = "Remove orphan" });
                }
                builder.schedule.Execute(() => {
                    if (builder == null) return;
                    foreach (var element in builder.Query<VisualElement>().ToList().Where(v => ownIds.Contains(v.name) && v.worldBound.width > 0)) {
                        if (!previous.TryGetValue(element.name, out var from)) continue;
                        var delta = from - element.worldBound.position;
                        if (delta.sqrMagnitude < 1 || !float.IsFinite(delta.x) || !float.IsFinite(delta.y)) continue;
                        element.experimental.animation.Start(0f, 1f, 150, (view, progress) => { var offset = delta * (1 - progress); view.style.translate = new Translate(offset.x, offset.y); builder?.MarkDirtyRepaint(); });
                    }
                });
                void Edit(string title, Action action) { Undo.RecordObject(settings, title); action(); foreach (var item in catalog.Where(e => layout.Placed.Contains(e.Key))) layout.Remember(item.Key, item.Label, item.Source, item.Category); EditorUtility.SetDirty(settings); DeferredSave.Request(settings); Refresh(); }
                static IMGUIContainer OrderButton(Action move, SdfIconType icon, string tooltip) {
                    var button = new IMGUIContainer(() => { if (Section.IconButton(GUILayoutUtility.GetRect(24, 20), icon, tooltip)) move(); });
                    button.style.width = 24; button.style.height = 20; button.style.flexShrink = 0;
                    return button;
                }
                static void Place(DebugLayout layout, DebugTab tab, string key) { if (tab.groups.Count is 0) tab.groups.Add(new DebugGroup()); if (tab.groups[0].rows.Count is 0) tab.groups[0].rows.Add(new DebugRow()); layout.Move(key, tab.groups[0].rows[0]); }
                static void Move<T>(List<T> items, T item, int delta) { var index = items.IndexOf(item); var next = Mathf.Clamp(index + delta, 0, items.Count - 1); items.RemoveAt(index); items.Insert(next, item); }
                static void Reorder<T>(List<T> items, T item, T before) { if (EqualityComparer<T>.Default.Equals(item, before)) return; items.Remove(item); items.Insert(items.IndexOf(before), item); }
                static void DragSource(VisualElement element, string key, string kind = "Element") {
                    var start = Vector2.zero;
                    element.RegisterCallback<PointerDownEvent>(e => start = e.position);
                    element.RegisterCallback<PointerMoveEvent>(e => {
                        if (e.pressedButtons is 0 || ((Vector2)e.position - start).sqrMagnitude < 36) return;
                        DragAndDrop.PrepareStartDrag(); DragAndDrop.SetGenericData("RiseOn.Debug." + kind, key); DragAndDrop.StartDrag(key); e.StopPropagation();
                    });
                }
                static void DropTarget(VisualElement target, Action<string> drop, string kind = "Element") {
                    target.RegisterCallback<DragUpdatedEvent>(e => { if (DragAndDrop.GetGenericData("RiseOn.Debug." + kind) is string) { DragAndDrop.visualMode = DragAndDropVisualMode.Move; target.style.opacity = .75f; e.StopPropagation(); } });
                    target.RegisterCallback<DragLeaveEvent>(_ => target.style.opacity = 1);
                    target.RegisterCallback<DragPerformEvent>(e => { if (DragAndDrop.GetGenericData("RiseOn.Debug." + kind) is not string key) return; DragAndDrop.AcceptDrag(); target.style.opacity = 1; drop(key); e.StopPropagation(); });
                }
            }
        }

        private static void Refresh() { layoutHash = null; builder?.MarkDirtyRepaint(); if (Event.current != null) RepaintUtils.Request(); }
        private static void Run(Action action) {
            try { action(); error = null; Refresh(); }
            catch (Exception exception) { error = exception.Message; }
        }

        internal static bool RemoveLayout(DebugProjectSettings settings, object container, Func<string, string, bool> confirm = null) {
            var layout = settings.tools.layout;
            var contents = new List<string>();
            var keys = new List<string>();
            string title;
            Action remove;
            switch (container) {
                case DebugTab tab:
                    title = "tab " + tab.label;
                    foreach (var group in tab.groups) { contents.Add("Group: " + group.label); AddRows(group.rows, contents, keys); }
                    remove = () => layout.tabs.Remove(tab);
                    break;
                case DebugGroup group:
                    title = "group " + group.label;
                    AddRows(group.rows, contents, keys);
                    remove = () => layout.tabs.First(tab => tab.groups.Contains(group)).groups.Remove(group);
                    break;
                case DebugRow row:
                    title = "row " + row.id;
                    keys.AddRange(row.elements);
                    remove = () => layout.tabs.SelectMany(tab => tab.groups).First(group => group.rows.Contains(row)).rows.Remove(row);
                    break;
                default: throw new ArgumentException("Unknown Debug layout container.", nameof(container));
            }
            foreach (var key in keys.Distinct()) {
                var element = DebugCatalog.Elements.FirstOrDefault(item => item.Key == key);
                var binding = layout.bindings.FirstOrDefault(item => item.key == key);
                contents.Add((element?.Label ?? binding?.label ?? "Orphan") + " · " + (element?.Source ?? binding?.source ?? "Unknown source") + "\n" + key);
            }
            var message = "Remove " + title + "?\n" + keys.Distinct().Count() + " element(s) return to Others.\n" + string.Join("\n", contents);
            if (contents.Count > 0 && !(confirm ?? Confirm)("Remove Debug " + title + "?", message)) return false;
            Undo.RecordObject(settings, "Remove Debug " + title);
            remove(); EditorUtility.SetDirty(settings); DeferredSave.Request(settings);
            if (builder != null) Refresh(); else layoutHash = null;
            return true;

            static bool Confirm(string title, string message) { return EditorUtility.DisplayDialog(title, message, "Remove", "Cancel"); }
            static void AddRows(IEnumerable<DebugRow> rows, List<string> contents, List<string> keys) {
                foreach (var row in rows) { contents.Add("Row: " + row.id); keys.AddRange(row.elements); }
            }
        }

    }
    [CustomEditor(typeof(DebugProjectSettings))]
    internal sealed class DebugSettingsInspector : UnityEditor.Editor {
        public override void OnInspectorGUI() { if (GUILayout.Button("Open Debug settings")) DebugSettingsProvider.Open(); }
    }
}