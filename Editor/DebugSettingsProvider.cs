using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RiseOn.Core.Editor;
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
        private static ScrollView pageScroll;
        private static IMGUIContainer topSurface, bottomSurface;
        private static string focusPath;
        private static DebugProjectSettings entryOwner;
        private static string selectedTab, selectedGroup, selectedRow;
        private static string catalogSearch = "";
        private static int previewWidth = 360, previewHeight = 600;
        private static Vector4 previewInsets = new(0, 24, 0, 16);
        private static string restoreNameFocus;
        private static string layoutHash, entrySnapshot;
        private static DebugPageCache presentation;
        private static bool reloading, drawn;
        [InitializeOnLoadMethod] private static void WatchReload() { AssemblyReloadEvents.beforeAssemblyReload += () => reloading = true; }
        [MenuItem("RiseOn/Debug", priority = 1000)]
        internal static void Open() { SettingsService.OpenProjectSettings(Page); }
        [SettingsProvider]
        private static SettingsProvider Create() {
            return new(Page, SettingsScope.Project) {
                activateHandler = (_, root) => {
                    presentation?.Dispose(); presentation = new DebugPageCache();
                    drawn = false; var settings = DebugProjectSettings.Find(); BeginVisit(settings);
                    var scroll = new ScrollView(); pageScroll = scroll; root.Add(scroll);
                    topSurface = new IMGUIContainer(DrawTop); scroll.Add(topSurface);
                    var menuHeading = new IMGUIContainer(() => { if (DebugProjectSettings.Find() == null) return; using var page = SettingsPage.Begin(); using var section = new Section("Menu", "Author the selected item below. The runtime preview contains no editing chrome.", barOnly: true); });
                    scroll.Add(menuHeading);
                    builder = new VisualElement(); builder.style.marginLeft = SettingsPage.Margin; builder.style.marginRight = SettingsPage.Margin; scroll.Add(builder);
                    bottomSurface = new IMGUIContainer(DrawBottom); scroll.Add(bottomSurface);
                    builder.schedule.Execute(() => {
                        var settings = DebugProjectSettings.Find(); TrackOwner(settings);
                        menuHeading.style.display = settings == null ? DisplayStyle.None : DisplayStyle.Flex;
                        var hash = settings == null ? "" : presentation.Read(settings).LayoutHash;
                        if (hash == layoutHash) return; layoutHash = hash;
                        try { DrawBuilder(settings); } catch (Exception exception) { error = exception.Message; }
                    }).Every(150);
                    Undo.undoRedoPerformed += Refresh;
                },
                deactivateHandler = () => { AskOnLeave(); tree.Dispose(); presentation?.Dispose(); presentation = null; Undo.undoRedoPerformed -= Refresh; builder = null; pageScroll = null; topSurface = bottomSurface = null; focusPath = null; layoutHash = null; },
                keywords = new[] { "Debug", "Tester", "Marketing", "flags", "cheat", "console", "capture", "build" }
            };

            static void AskOnLeave() {
                var settings = entryOwner;
                if (!drawn || reloading || settings == null || !DebugCompiler.Changed(settings, entrySnapshot) || DebugCompiler.IsApplied(settings)) return;
                var baseline = entrySnapshot;
                var apply = DebugSettingsActions.Guard(settings, () => DebugCompiler.Apply(settings));
                var discard = DebugSettingsActions.Guard(settings, () => DebugCompiler.Discard(settings, baseline));
                // Teardown never discards authoring. Closing or canceling this choice keeps it.
                EditorApplication.delayCall += () => DebugSettingsActions.ConfirmLeave(apply, discard);
                drawn = false;
            }

            static void DrawTop() {
                using var page = SettingsPage.Begin();
                var settings = DebugProjectSettings.Find();
                drawn = true;
                TrackOwner(settings);
                if (settings == null) {
                    new SettingsIssue(BuildTarget.NoTarget, true, DebugCompiler.Issues(null)[0], "Create Debug settings", () => Run(() => {
                        var created = DebugProjectSettings.Create(); Undo.RegisterCreatedObjectUndo(created, "Create Debug settings"); TrackOwner(created); Refresh();
                    })).Draw();
                    return;
                }
                var view = presentation.Read(settings);
                DrawIssues(settings, view);
                if (error != null) HelpBoxUtility.Draw(error, MessageType.Error);
                var applied = view.Applied;
                var compiled = applied && DebugCompiled.ConfigHash == view.Hash && DebugSdk.BuildType == DebugPlaySettings.instance.selection;
                var busy = EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode;
                if (HelpBoxUtility.Draw(EditorApplication.isCompiling ? "Compiling; wait before Play." : compiled ? "Applied and compiled." : applied ? "Applied; waiting for compilation." : "Unapplied flags or tools.", compiled && !busy ? MessageType.Info : MessageType.Warning,
                    new GUIContent(DebugApply.Label, (applied ? "" : view.UnappliedReason + "\n") + "Generate all build types and save tool settings. Scripts change only through Refactor."), !busy && !compiled))
                    ConfirmOwned(settings, DebugApply.Label, "Generate flags for all build types and save tool settings?\nScripts change only through Refactor.", DebugApply.Label, () => DebugCompiler.Apply(settings));
                using (new EditorGUI.DisabledScope(busy)) ChoiceFieldUtility.Enum(new GUIContent("Play type", "Saved in UserSettings. Player builds choose their own type. Wait for compilation before Play."), DebugPlaySettings.instance.selection, picked => Run(() => DebugPlaySettings.instance.Select(picked)), false);
                var root = tree.Begin(settings);
                using (var section = Section.Foldout("RiseOn.Debug.Flags", "Debug flags", "Keys and compile-time Propositions. Only build type leaves are accepted.", buttons: 1, padded: false, onFold: (open, alt) => { if (alt) Section.SetExpandedRecursively(root.Children["flags"], open); }, showArrow: root.Children["flags"].Children.Count > 0)) {
                    var flags = root.Children["flags"];
                    var resolver = (IOrderedCollectionResolver)flags.ChildResolver;
                    SectionRows.AddButton<int>(section, 0, "flag", null, _ => {
                        var key = "NewFlag"; var suffix = 1;
                        while (settings.flags.Any(flag => flag.key == key)) key = "NewFlag" + suffix++;
                        resolver.QueueAdd(new object[] { new DebugFlag { key = key } });
                        SessionState.SetBool("RiseOn.Debug.Flags", true);
                    });
                    if (section.Open) {
                        flagRows.Draw(flags.Children.Count, i => DrawFlagRow(flags.Children[i]), "No Debug flags", (from, to) => {
                            var flag = settings.flags[from]; resolver.QueueRemoveAt(from); resolver.QueueInsertAt(to, new object[] { flag });
                        }, i => Run(() => {
                            var flag = settings.flags[i];
                            var disclosure = FlagRemovalMessage(flag);
                            ConfirmOwned(settings, "Remove Debug flag", disclosure, "Remove", () => {
                                if (!settings.flags.Contains(flag) || FlagRemovalMessage(flag) != disclosure) throw new InvalidOperationException("Flag selection or affected usages changed. Review removal again.");
                                Undo.RecordObject(settings, "Remove Debug flag"); settings.flags.Remove(flag); EditorUtility.SetDirty(settings); DeferredSave.Request(settings); tree.Dispose();
                            });
                        }), "Remove Debug flag", marksFirstRow: true);
                        var renameCandidates = view.Renames;
                        if (view.GeneratedInputIssue == null && renameCandidates.Count > 0) {
                            HelpBoxUtility.Draw("Preview renames before selecting " + DebugApply.Label + ". Refactor edits only the callers you reviewed.", MessageType.Info);
                            if (GUILayout.Button("Preview renames")) Run(() => {
                                var renames = DebugCompiler.Renames(settings);
                                flagPlan = CodeRename.Preview(typeof(DebugFlags), renames);
                                keyPlan = CodeRename.Preview(typeof(DebugFlagKey), renames);
                                planFiles = flagPlan.Paths.Concat(keyPlan.Paths).Distinct().Append(DebugCompiler.SharedInput).ToDictionary(path => path, File.ReadAllBytes);
                                planHash = settings.Hash();
                            });
                            if (flagPlan != null && keyPlan != null) {
                                EditorGUILayout.LabelField("Callers", string.Join(", ", flagPlan.Paths.Concat(keyPlan.Paths).Distinct()), EditorStyles.wordWrappedLabel);
                                if (GUILayout.Button("Refactor")) Run(() => {
                                    var renames = DebugCompiler.Renames(settings);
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
                ScrollToField(root, settings, topSurface); tree.End();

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
                        tools.Children["statsInterval"].Draw(new GUIContent("Stats interval", "Seconds between HUD updates. 1% Low uses up to 600 recent unscaled frame times."));
                    }
                }
                using (var section = Section.Foldout("RiseOn.Debug.Overlay", "Overlay", "Set the Debug button and statistics separately inside the safe area. Offsets apply to the anchored edges.", onFold: (open, alt) => { if (alt) Section.SetExpandedRecursively(root.Children["tools"], open); })) {
                    if (section.Open) {
                        var tools = root.Children["tools"];
                        foreach (var name in new[] { "sortingOrder", "showVisibilityToggle", "bubbleAnchor", "bubbleOffset", "statsAnchor", "statsOffset", "gestureTaps", "gestureInterval", "gestureSize" }) tools.Children[name].Draw();
                    }
                }
                ScrollToField(root, settings, bottomSurface); tree.End();
                using (var section = Section.Foldout("RiseOn.Debug.Details", "Advanced details", open: false)) {
                    if (section.Open) {
                        HelpBoxUtility.Draw("Player builds choose their own type; CLI defaults to Final. Play type is local to this machine. Revert restores authoring only, including after Refactor.", MessageType.Info);
                        EditorGUILayout.SelectableLabel("-riseonBuildType Final|Tester|Marketing", GUILayout.Height(EditorGUIUtility.singleLineHeight));
                        if (File.Exists(DebugCompiler.Snapshot) && GUILayout.Button("Revert authoring edits")) ConfirmOwned(settings, "Revert authoring edits", "Restore applied flags and tool settings?\nRefactored scripts stay as edited.", "Revert authoring edits", () => DebugCompiler.Revert(settings));
                        if (File.Exists(DebugCompiler.SharedInput) && GUILayout.Button("Generated input")) AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(DebugCompiler.SharedInput));
                        EditorGUILayout.LabelField("Trial defaults", "Button at middle left, stats at top right. Reset bubble position restores the configured anchor.", EditorStyles.wordWrappedLabel);
                    }
                }
            }

            static void DrawBuilder(DebugProjectSettings settings) {
                if (settings == null) { builder.Clear(); return; }
                var layout = settings.tools.layout;
                var ownIds = new HashSet<string>(layout.Placed.Concat(layout.tabs.Select(t => t.id)).Concat(layout.tabs.SelectMany(t => t.groups).Select(g => g.id)).Concat(layout.tabs.SelectMany(t => t.groups).SelectMany(g => g.rows).Select(r => r.id)));
                ownIds.UnionWith(ownIds.Select(id => "author:" + id).ToArray());
                var previous = builder.Query<VisualElement>().ToList().Where(v => ownIds.Contains(v.name) && v.worldBound.width > 0).GroupBy(v => v.name).ToDictionary(g => g.Key, g => g.First().worldBound.position);
                builder.Clear();
                var catalog = DebugCatalog.Elements.OrderBy(e => e.Category).ThenBy(e => e.Label).ThenBy(e => e.Key).ToArray();
                var placed = new HashSet<string>(layout.Placed);
                if (!layout.tabs.Any(tab => tab.id == selectedTab)) { selectedTab = layout.tabs.FirstOrDefault()?.id; selectedGroup = selectedRow = null; }
                var workspace = new VisualElement(); builder.Add(workspace);
                workspace.style.marginTop = 6; workspace.style.marginBottom = 6;
                var authoring = new VisualElement(); authoring.style.flexGrow = 1; authoring.style.minWidth = 0; workspace.Add(authoring);
                var previewPane = new VisualElement(); previewPane.style.flexShrink = 0; workspace.Add(previewPane);
                var dark = EditorGUIUtility.isProSkin;
                var hover = dark ? new Color(1, 1, 1, .07f) : new Color(0, 0, 0, .06f);
                var active = dark ? new Color(.18f, .37f, .58f) : new Color(.68f, .81f, .94f);
                var stripe = dark ? new Color(1, 1, 1, .025f) : new Color(0, 0, 0, .03f);
                static Label Caption(string text, int width = 0) {
                    var label = new Label(text) { pickingMode = PickingMode.Ignore };
                    label.style.minWidth = 0; label.style.unityTextAlign = TextAnchor.MiddleLeft;
                    label.style.whiteSpace = WhiteSpace.NoWrap; label.style.overflow = Overflow.Hidden; label.style.textOverflow = TextOverflow.Ellipsis;
                    if (width > 0) { label.style.width = width; label.style.flexShrink = 0; }
                    else { label.style.flexGrow = 1; label.style.flexBasis = 0; }
                    return label;
                }
                var restoreId = restoreNameFocus; restoreNameFocus = null;
                IMGUIContainer inspector = null;
                var navigationItems = new List<(VisualElement button, string id)>();
                var columns = new VisualElement(); columns.style.flexDirection = FlexDirection.Row; authoring.Add(columns);
                var treePane = new VisualElement(); treePane.style.flexGrow = 1; treePane.style.minWidth = 0; treePane.style.flexBasis = 240; columns.Add(treePane);
                var treeHeader = new VisualElement(); treeHeader.style.flexDirection = FlexDirection.Row; treeHeader.style.height = 24; treePane.Add(treeHeader);
                var heading = Caption("Structure"); heading.style.unityFontStyleAndWeight = FontStyle.Bold; treeHeader.Add(heading);
                treeHeader.Add(new Button(() => Edit("Add Debug tab", () => { var tab = new DebugTab(); layout.tabs.Add(tab); Select(tab.id); })) { text = "Add tab" });
                var navigation = new ScrollView(); navigation.style.maxHeight = 220; navigation.style.minWidth = 0; treePane.Add(navigation);
                foreach (var tab in layout.tabs) {
                    var tabItem = NamedItem(tab.label, tab.id, 0, "Tab", () => Select(tab.id), value => {
                        if (layout.tabs.Contains(tab)) tab.label = value;
                    });
                    DropTarget(tabItem, id => { var moving = layout.tabs.FirstOrDefault(t => t.id == id); if (moving != null) Edit("Order Debug tabs", () => Reorder(layout.tabs, moving, tab)); }, "Tab");
                    DropTarget(tabItem, key => Edit("Place Debug element", () => Place(layout, tab, key)));
                    foreach (var group in tab.groups) {
                        var groupItem = NamedItem(group.label, group.id, 1, "Group", () => Select(tab.id, group.id), value => {
                            if (layout.tabs.Contains(tab) && tab.groups.Contains(group)) group.label = value;
                        });
                        DropTarget(groupItem, id => { var moving = tab.groups.FirstOrDefault(g => g.id == id); if (moving != null) Edit("Order Debug groups", () => Reorder(tab.groups, moving, group)); }, "Group");
                        DropTarget(groupItem, key => Edit("Place Debug element", () => { if (group.rows.Count == 0) group.rows.Add(new DebugRow()); layout.Move(key, group.rows[0]); }));
                        foreach (var row in group.rows) {
                            var rowItem = Item("Row " + (group.rows.IndexOf(row) + 1) + " · " + row.elements.Count + (row.elements.Count == 1 ? " tool" : " tools"), row.id, 2, () => Select(tab.id, group.id, row.id)); DragSource(rowItem, row.id, "Row");
                            DropTarget(rowItem, id => { var moving = group.rows.FirstOrDefault(r => r.id == id); if (moving != null) Edit("Order Debug rows", () => Reorder(group.rows, moving, row)); }, "Row");
                            DropTarget(rowItem, key => Edit("Move Debug element", () => layout.Move(key, row)));
                        }
                    }
                }
                if (layout.tabs.Count == 0) navigation.Add(new Label("Add a tab to curate tools. Unplaced declarations remain in Others."));
                inspector = new IMGUIContainer(() => {
                    var tab = layout.tabs.FirstOrDefault(t => t.id == selectedTab);
                    var group = tab?.groups.FirstOrDefault(g => g.id == selectedGroup);
                    var row = group?.rows.FirstOrDefault(r => r.id == selectedRow);
                    if (tab == null) { EditorGUILayout.LabelField("Select an item to edit it.", EditorStyles.wordWrappedLabel); return; }
                    var kind = row != null ? "row" : group != null ? "group" : "tab";
                    var identity = row?.id ?? group?.id ?? tab.id;
                    using (new EditorGUILayout.HorizontalScope(GUILayout.Height(24))) {
                        GUILayout.Label(new GUIContent("Selected " + kind, identity), EditorStyles.boldLabel);
                        GUILayout.FlexibleSpace();
                        if (Section.IconButton(GUILayoutUtility.GetRect(22, 20, GUILayout.Width(22)), SdfIconType.Clipboard, "Copy ID: " + identity)) EditorGUIUtility.systemCopyBuffer = identity;
                        var index = row != null ? group.rows.IndexOf(row) : group != null ? tab.groups.IndexOf(group) : layout.tabs.IndexOf(tab);
                        var count = row != null ? group.rows.Count : group != null ? tab.groups.Count : layout.tabs.Count;
                        using (new EditorGUI.DisabledScope(index <= 0))
                            if (Section.IconButton(GUILayoutUtility.GetRect(22, 20, GUILayout.Width(22)), SdfIconType.ArrowUp, "Move " + kind + " up")) Order(-1);
                        using (new EditorGUI.DisabledScope(index >= count - 1))
                            if (Section.IconButton(GUILayoutUtility.GetRect(22, 20, GUILayout.Width(22)), SdfIconType.ArrowDown, "Move " + kind + " down")) Order(1);
                    }
                    using var actions = new EditorGUILayout.HorizontalScope();
                    if (row == null && GUILayout.Button(group == null ? "Add group" : "Add row")) Edit("Add Debug " + (group == null ? "group" : "row"), () => {
                        if (group == null) { var added = new DebugGroup(); tab.groups.Add(added); Select(tab.id, added.id); }
                        else { var added = new DebugRow(); group.rows.Add(added); Select(tab.id, group.id, added.id); }
                    });
                    if (GUILayout.Button("Remove " + kind)) Run(() => RemoveLayout(settings, (object)row ?? group ?? (object)tab));
                    void Order(int delta) { Edit("Move Debug " + kind, () => { if (row != null) Move(group.rows, row, delta); else if (group != null) Move(tab.groups, group, delta); else Move(layout.tabs, tab, delta); }); }
                });
                inspector.style.flexGrow = 1; inspector.style.flexBasis = 240; inspector.style.minWidth = 0; columns.Add(inspector);
                columns.RegisterCallback<GeometryChangedEvent>(e => {
                    var narrow = e.newRect.width < 540;
                    columns.style.flexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
                    inspector.style.marginLeft = narrow ? 0 : 12;
                    inspector.style.marginTop = narrow ? 6 : 0;
                    treePane.style.flexBasis = inspector.style.flexBasis = narrow ? new StyleLength(StyleKeyword.Auto) : new StyleLength(240);
                });
                var bar = new VisualElement(); bar.style.flexDirection = FlexDirection.Row; bar.style.marginTop = 10; bar.style.height = 24; authoring.Add(bar);
                var title = Caption("Catalog", 72); title.style.unityFontStyleAndWeight = FontStyle.Bold; bar.Add(title);
                var search = new UnityEditor.UIElements.ToolbarSearchField { value = catalogSearch, tooltip = "Search declarations, then drag a tool into the structure or preview." };
                search.style.flexGrow = 1; search.style.flexShrink = 1; search.style.minWidth = 0; search.style.alignSelf = Align.Center; bar.Add(search);
                var catalogView = new ScrollView(); catalogView.style.maxHeight = 240; authoring.Add(catalogView);
                search.RegisterValueChangedCallback(e => { catalogSearch = e.newValue; catalogView.scrollOffset = Vector2.zero; });
                var stripeIndex = 0;
                foreach (var element in catalog) {
                    var item = new VisualElement { tooltip = element.Category + " / " + element.Label + "\n" + element.Source + "\n" + element.Key + "\nAvailability: " + (element.AvailabilitySource ?? "Always") };
                    item.style.flexDirection = FlexDirection.Row; item.style.flexShrink = 0; item.style.height = 23;
                    item.style.paddingLeft = item.style.paddingRight = 6;
                    var normal = stripeIndex++ % 2 == 0 ? stripe : Color.clear; item.style.backgroundColor = normal;
                    item.RegisterCallback<PointerEnterEvent>(_ => item.style.backgroundColor = hover);
                    item.RegisterCallback<PointerLeaveEvent>(_ => item.style.backgroundColor = normal);
                    item.Add(Caption(element.Label));
                    var category = Caption(element.Category); category.style.opacity = .78f; item.Add(category);
                    var type = Caption(element.Kind, 60); type.style.opacity = .8f; item.Add(type);
                    var status = Caption(placed.Contains(element.Key) ? "" : "New", 36); status.style.unityTextAlign = TextAnchor.MiddleRight; item.Add(status);
                    catalogView.Add(item); DragSource(item, element.Key);
                    void Filter(string text) { item.style.display = (element.Label + element.Category).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 ? DisplayStyle.Flex : DisplayStyle.None; }
                    Filter(catalogSearch); search.RegisterValueChangedCallback(e => Filter(e.newValue));
                }
                foreach (var orphan in placed.Where(k => catalog.All(e => e.Key != k))) {
                    var old = layout.bindings.FirstOrDefault(b => b.key == orphan);
                    var message = "Orphan: " + (old == null ? orphan : old.label + " · " + old.source + "\n" + orphan);
                    var choices = catalog.Where(e => !placed.Contains(e.Key)).ToArray(); var selected = 0;
                    authoring.Add(new IMGUIContainer(() => {
                        HelpBoxUtility.Draw(message, MessageType.Warning);
                        if (choices.Length > 0) {
                            ChoiceFieldUtility.Value(new GUIContent("Reattach to"), choices.Select((e, i) => (e.Label + " · " + e.Category, i)).ToArray(), selected, value => selected = value);
                            if (GUILayout.Button("Reattach")) Edit("Reattach Debug element", () => { var row = layout.tabs.SelectMany(t => t.groups).SelectMany(g => g.rows).First(r => r.elements.Contains(orphan)); var index = row.elements.IndexOf(orphan); row.elements.Remove(orphan); layout.Move(choices[selected].Key, row, index); });
                        }
                        if (GUILayout.Button("Remove orphan")) ConfirmOwned(settings, "Remove Debug orphan", message + "\nRemove this saved placement?", "Remove orphan", () => Edit("Remove Debug orphan", () => layout.Move(orphan, null)));
                    }));
                }
                previewPane.Add(new IMGUIContainer(() => { using var section = new Section("Runtime preview", "Representative runtime rendering. Drag placements here; edit the selected item above.", barOnly: true); }));
                var preview = new VisualElement(); preview.style.height = previewHeight; preview.style.width = previewWidth; preview.style.maxWidth = Length.Percent(100); preview.style.position = Position.Relative;
                preview.AddToClassList("debug-preview");
                if (settings.tools.style != null) preview.styleSheets.Add(settings.tools.style);
                DebugTheme.Apply(preview, EditorGUIUtility.isProSkin);
                preview.schedule.Execute(() => DebugTheme.Apply(preview, EditorGUIUtility.isProSkin)).Every(250);
                var safePreview = new VisualElement { pickingMode = PickingMode.Ignore }; safePreview.style.position = Position.Absolute; preview.Add(safePreview);
                void ArrangePreview() {
                    var side = workspace.contentRect.width >= previewWidth + 556;
                    workspace.style.flexDirection = side ? FlexDirection.Row : FlexDirection.Column;
                    previewPane.style.width = side ? new StyleLength(previewWidth) : new StyleLength(Length.Percent(100));
                    previewPane.style.marginLeft = side ? 16 : 0; previewPane.style.marginTop = side ? 0 : 10;
                }
                workspace.RegisterCallback<GeometryChangedEvent>(e => { if (e.newRect.width != e.oldRect.width) ArrangePreview(); });
                previewPane.Add(new IMGUIContainer(() => {
                    using (new EditorGUILayout.HorizontalScope()) {
                        GUILayout.Label("Width", GUILayout.Width(42));
                        EditorGUI.BeginChangeCheck();
                        var width = EditorGUILayout.IntSlider(previewWidth, 280, 800);
                        if (EditorGUI.EndChangeCheck()) { previewWidth = width; preview.style.width = width; ArrangePreview(); }
                        if (Section.IconButton(GUILayoutUtility.GetRect(22, 20, GUILayout.Width(22)), SdfIconType.ArrowClockwise, "Rotate preview")) {
                            var landscape = previewHeight > previewWidth; previewHeight = landscape ? 360 : 600; previewWidth = landscape ? 640 : 360;
                            preview.style.width = previewWidth; preview.style.height = previewHeight; ArrangePreview();
                        }
                    }
                    var insets = previewInsets;
                    EditorGUI.BeginChangeCheck();
                    using (new EditorGUILayout.HorizontalScope()) {
                        GUILayout.Label(new GUIContent("Insets", "Left, top, right and bottom in preview units. Runtime uses Screen.safeArea."), GUILayout.Width(42));
                        insets.x = Inset("L", "Left", insets.x); insets.y = Inset("T", "Top", insets.y);
                        insets.z = Inset("R", "Right", insets.z); insets.w = Inset("B", "Bottom", insets.w);
                    }
                    if (EditorGUI.EndChangeCheck()) { previewInsets = insets; SetInsets(insets); }
                    static float Inset(string caption, string edge, float value) {
                        GUILayout.Label(new GUIContent(caption, edge), EditorStyles.miniLabel, GUILayout.Width(11));
                        return EditorGUILayout.FloatField(value, GUILayout.MinWidth(20));
                    }
                }));
                preview.style.alignSelf = Align.Center; preview.style.marginTop = 5; previewPane.Add(preview);
                void SetInsets(Vector4 value) { safePreview.style.left = Mathf.Max(0, value.x); safePreview.style.top = Mathf.Max(0, value.y); safePreview.style.right = Mathf.Max(0, value.z); safePreview.style.bottom = Mathf.Max(0, value.w); }
                SetInsets(previewInsets);
                safePreview.Add(DebugMenu.Render(layout, true, (key, cell) => { DragSource(cell, key); cell.SetEnabled(true); foreach (var control in cell.Children()) control.pickingMode = PickingMode.Ignore; }, id => SessionState.SetString("RiseOn.Debug.PreviewTab", id), SessionState.GetString("RiseOn.Debug.PreviewTab", "others"), () => builder?.MarkDirtyRepaint()));
                var menu = preview.Q("debug-menu"); menu.style.top = 4; menu.style.bottom = 4;
                foreach (var tab in layout.tabs) {
                    var tabView = menu.Q(tab.id); var tabButton = menu.Q<Button>("tab-button:" + tab.id);
                    if (tabView == null || tabButton == null) continue;
                    tabButton.clicked += () => Select(tab.id); DragSource(tabButton, tab.id, "Tab");
                    DropTarget(tabButton, id => { var moving = layout.tabs.FirstOrDefault(t => t.id == id); if (moving != null) Edit("Order Debug tabs", () => Reorder(layout.tabs, moving, tab)); }, "Tab");
                    DropTarget(tabButton, key => Edit("Move Debug element to tab", () => { Place(layout, tab, key); SessionState.SetString("RiseOn.Debug.PreviewTab", tab.id); }));
                    DropTarget(tabView, key => Edit("Place Debug element", () => Place(layout, tab, key)));
                    foreach (var group in tab.groups) {
                        var fold = tabView.Q<Foldout>(group.id); if (fold == null) continue;
                        foreach (var row in group.rows) {
                            var rowView = fold.Q(row.id); if (rowView == null) continue;
                            DropTarget(rowView, key => Edit("Move Debug element", () => layout.Move(key, row)));
                            DropTarget(rowView, id => { var moving = group.rows.FirstOrDefault(r => r.id == id); if (moving != null) Edit("Order Debug rows", () => Reorder(group.rows, moving, row)); }, "Row");
                            foreach (var key in row.elements.ToArray()) {
                                var cell = rowView.Q(key); if (cell == null) continue;
                                DropTarget(cell, moving => Edit("Order Debug element", () => layout.Move(moving, row, row.elements.IndexOf(key))));
                            }
                        }
                    }
                }
                var others = menu.Q("others"); if (others != null) DropTarget(others, key => Edit("Return Debug element to Others", () => layout.Move(key, null)));
                var othersButton = menu.Q<Button>("tab-button:others"); if (othersButton != null) DropTarget(othersButton, key => Edit("Return Debug element to Others", () => { layout.Move(key, null); SessionState.SetString("RiseOn.Debug.PreviewTab", "others"); }));
                void Select(string tab, string group = null, string row = null) {
                    selectedTab = tab; selectedGroup = group; selectedRow = row;
                    foreach (var item in navigationItems) Highlight(item.button, item.id, false);
                    inspector?.MarkDirtyRepaint();
                }
                void Highlight(VisualElement item, string id, bool over) {
                    var selected = id == (selectedRow ?? selectedGroup ?? selectedTab);
                    item.style.backgroundColor = selected ? active : over ? hover : Color.clear;
                    item.style.unityFontStyleAndWeight = selected || item.ClassListContains("author-tab") ? FontStyle.Bold : FontStyle.Normal;
                }
                VisualElement NamedItem(string label, string id, int depth, string kind, Action select, Action<string> rename) {
                    var item = CreateNameRow(label, id, depth, select, (value, keepFocus) => {
                        if (navigation.panel == null || builder == null || !builder.Contains(navigation)) return;
                        restoreNameFocus = keepFocus ? id : null;
                        Edit("Rename Debug " + kind, () => rename(value));
                    }, out var grip, out var field);
                    DragSource(grip, id, kind);
                    if (depth == 0) item.AddToClassList("author-tab");
                    Highlight(item, id, false);
                    item.RegisterCallback<PointerEnterEvent>(_ => Highlight(item, id, true));
                    item.RegisterCallback<PointerLeaveEvent>(_ => Highlight(item, id, false));
                    navigationItems.Add((item, id)); navigation.Add(item);
                    if (restoreId == id) field.schedule.Execute(() => { if (field.panel != null) field.Focus(); });
                    return item;
                }
                Button Item(string label, string id, int depth, Action select) {
                    var item = new Button(select) { name = "author:" + id, text = label, tooltip = label + "\nID: " + id + "\nDrag to reorder within its parent, or drop a declaration here." };
                    item.style.unityTextAlign = TextAnchor.MiddleLeft; item.style.overflow = Overflow.Hidden; item.style.textOverflow = TextOverflow.Ellipsis; item.style.whiteSpace = WhiteSpace.NoWrap;
                    item.style.height = 23; item.style.flexShrink = 0; item.style.paddingLeft = 7 + 16 * depth;
                    item.style.marginTop = item.style.marginBottom = item.style.marginLeft = item.style.marginRight = 0;
                    item.style.borderTopWidth = item.style.borderBottomWidth = item.style.borderLeftWidth = item.style.borderRightWidth = 0;
                    item.style.borderTopLeftRadius = item.style.borderTopRightRadius = item.style.borderBottomLeftRadius = item.style.borderBottomRightRadius = 2;
                    item.style.backgroundImage = StyleKeyword.None;
                    if (depth == 0) item.AddToClassList("author-tab");
                    Highlight(item, id, false);
                    item.RegisterCallback<PointerEnterEvent>(_ => Highlight(item, id, true));
                    item.RegisterCallback<PointerLeaveEvent>(_ => Highlight(item, id, false));
                    navigationItems.Add((item, id)); navigation.Add(item); return item;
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
                void Edit(string title, Action action) {
                    if (settings == null || DebugProjectSettings.Find() != settings || !ReferenceEquals(settings.tools.layout, layout)) throw new InvalidOperationException("Debug authoring changed; select the current item again.");
                    Undo.RecordObject(settings, title); action(); foreach (var item in catalog.Where(e => layout.Placed.Contains(e.Key))) layout.Remember(item.Key, item.Label, item.Source, item.Category); EditorUtility.SetDirty(settings); DeferredSave.Request(settings); Refresh();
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

        // Keep text selection independent of the pointer gesture that reorders a tab or group.
        internal static VisualElement CreateNameRow(string label, string id, int depth, Action select,
            Action<string, bool> rename, out Button grip, out TextField field) {
            var item = new VisualElement { name = "author:" + id };
            item.style.flexDirection = FlexDirection.Row;
            item.style.height = 23; item.style.flexShrink = 0; item.style.alignItems = Align.Center;
            item.style.paddingLeft = 2 + depth * 16;
            grip = new Button(select) { text = "≡", tooltip = "Select or drag to reorder" };
            grip.style.width = 20; grip.style.height = 20; grip.style.flexShrink = 0;
            grip.style.marginLeft = grip.style.marginRight = 0;
            grip.style.paddingLeft = grip.style.paddingRight = 0;
            item.Add(grip);
            field = new TextField { name = "name:" + id, isDelayed = true, tooltip = "ID: " + id };
            field.SetValueWithoutNotify(label ?? "");
            field.style.minWidth = 0; field.style.flexGrow = 1; field.style.flexBasis = 0;
            field.RegisterCallback<FocusInEvent>(_ => select());
            var commitByKeyboard = false;
            field.RegisterCallback<KeyDownEvent>(e => commitByKeyboard = e.keyCode is KeyCode.Return or KeyCode.KeypadEnter, TrickleDown.TrickleDown);
            field.RegisterCallback<KeyUpEvent>(_ => commitByKeyboard = false);
            field.RegisterValueChangedCallback(e => { if (e.newValue != e.previousValue) rename(e.newValue, commitByKeyboard); });
            item.Add(field);
            return item;
        }

        private static void DrawFlagRow(InspectorProperty row) {
            var key = row.Children[nameof(DebugFlag.key)];
            using var item = Section.Foldout(row, "", titleField: key, listItem: true);
            if (focusPath != null && focusPath == key.UnityPropertyPath && SettingsFocus.Asset == entryOwner &&
                topSurface != null && Event.current.type == EventType.Repaint) {
                ScrollTo(item.Bar.position, topSurface);
                focusPath = null;
            }
            if (!item.Open) return;
            // Draw the original Odin property to preserve the filtered proposition picker and Undo.
            var previous = GUIHelper.ActualLabelWidth;
            try {
                EditorGUIUtility.labelWidth = Mathf.Clamp(Mathf.Round(EditorGUIUtility.labelWidth * .4f), 48, 84);
                row.Children[nameof(DebugFlag.condition)].Draw(null);
            } finally { GUIHelper.ActualLabelWidth = previous; }

            // Use this property's identity even while a reorder is queued. Reserve one line on every event.
            var line = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            if (Event.current.type != EventType.Repaint || row.ValueEntry.WeakSmartValue is not DebugFlag flag) return;
            var identity = flag.key + "\nStable ID: " + flag.id;
            var unit = Mathf.Floor(Mathf.Min(line.width, 320) / 10);
            DrawStatus(DebugBuildType.Final, "F", 0, 3);
            DrawStatus(DebugBuildType.Tester, "T", 3, 3);
            DrawStatus(DebugBuildType.Marketing, "M", 6, 4);

            void DrawStatus(DebugBuildType type, string abbreviation, int start, int span) {
                var enabled = presentation.Read(entryOwner).Status(flag, type);
                var state = enabled switch { true => "on", false => "off", _ => "invalid" };
                var style = enabled == false ? EditorStyles.miniLabel : EditorStyles.miniBoldLabel;
                var cell = new Rect(line.x + start * unit, line.y, span * unit, line.height);
                var content = new GUIContent(type + " " + state, identity + "\n" + type + ": " + (enabled.HasValue ? state : "invalid tree"));
                if (style.CalcSize(content).x > cell.width) content.text = abbreviation + " " + state;
                GUI.Label(cell, content, style);
            }
        }

        internal static string BeginVisit(DebugProjectSettings settings) {
            TrackOwner(settings);
            // A new visit starts from its current authoring, including edits retained by Cancel.
            return entrySnapshot = settings == null ? null : EditorJsonUtility.ToJson(settings);
        }

        private static void TrackOwner(DebugProjectSettings settings) {
            if (entryOwner == settings) return;
            entryOwner = settings; entrySnapshot = settings == null ? null : EditorJsonUtility.ToJson(settings);
            flagPlan = keyPlan = null; planFiles = null; planHash = null;
            restoreNameFocus = null;
            error = null;
            selectedTab = selectedGroup = selectedRow = null; layoutHash = null;
        }

        private static void ConfirmOwned(DebugProjectSettings settings, string title, string message, string accept, Action action) {
            var guarded = DebugSettingsActions.Guard(settings, () => Run(action));
            DebugSettingsActions.Confirm(title, message, accept, guarded);
        }

        private static void DrawIssues(DebugProjectSettings settings, DebugPageCache.Snapshot view) {
            foreach (var message in view.Issues) {
                var path = view.IssuePaths[message];
                if (path != null) {
                    new SettingsIssue(BuildTarget.NoTarget, true, message, message == "Flag IDs must be positive and unique." ? "Review flags" : "Edit", () => {
                        var section = path.StartsWith("flags", StringComparison.Ordinal) ? "Flags" : path is "tools.showVisibilityToggle" or "tools.sortingOrder" or "tools.gestureTaps" or "tools.gestureInterval" or "tools.gestureSize" or "tools.bubbleAnchor" or "tools.statsAnchor" or "tools.bubbleOffset" or "tools.statsOffset" ? "Overlay" : "Tools";
                        SessionState.SetBool("RiseOn.Debug." + section, true);
                        focusPath = path; SettingsFocus.Request(settings, path);
                    }).Draw();
                } else if (view.LayoutIssues.Contains(message)) {
                    new SettingsIssue(BuildTarget.NoTarget, true, message, "Review menu", () => { if (builder != null) pageScroll?.ScrollTo(builder); }).Draw();
                } else if (message.StartsWith("Debug tool assets must be outside", StringComparison.Ordinal)) {
                    var asset = new UnityEngine.Object[] { settings.tools.panel, settings.tools.style, settings.tools.panel == null ? null : settings.tools.panel.themeStyleSheet }.FirstOrDefault(a => a != null && message.EndsWith(AssetDatabase.GetAssetPath(a), StringComparison.Ordinal));
                    new SettingsIssue(BuildTarget.NoTarget, true, message, asset == null ? null : "Select tool asset", asset == null ? null : () => { Selection.activeObject = asset; EditorGUIUtility.PingObject(asset); }).Draw();
                } else new SettingsIssue(BuildTarget.NoTarget, true, message).Draw();
            }
        }

        internal static string IssuePath(DebugProjectSettings settings, string message) {
            if (message == "Flag IDs must be positive and unique.") {
                var index = settings.flags.FindIndex(f => f.id < 1 || settings.flags.Count(other => other.id == f.id) > 1);
                return "flags.Array.data[" + index + "].key";
            }
            if (message == "Flag keys must be unique.") return "flags.Array.data[" + settings.flags.FindIndex(f => settings.flags.Count(other => other.key == f.key) > 1) + "].key";
            for (var i = 0; i < settings.flags.Count; ++i) {
                var flag = settings.flags[i];
                if (message == "Invalid C# flag key: " + flag.key) return "flags.Array.data[" + i + "].key";
                foreach (var type in new[] { DebugBuildType.Final, DebugBuildType.Tester, DebugBuildType.Marketing }) {
                    try { DebugFlagCompiler.Translate(flag.condition, type); }
                    catch (Exception exception) { if (message == flag.key + ": " + exception.Message) return "flags.Array.data[" + i + "].condition"; break; }
                }
            }
            var tools = settings.tools;
            return message switch {
                DebugToolsConfig.SortingOrderIssue => "tools.sortingOrder",
                "Log entries/text/per-entry budgets are invalid." => tools.logEntries < 1 ? "tools.logEntries" : tools.logTextBytes < 128 ? "tools.logTextBytes" : "tools.logEntryBytes",
                "Stats interval must be positive and finite." => "tools.statsInterval",
                "Recovery gesture requires at least two taps, positive interval and size." => tools.gestureTaps < 2 ? "tools.gestureTaps" : !float.IsFinite(tools.gestureInterval) || tools.gestureInterval <= 0 ? "tools.gestureInterval" : "tools.gestureSize",
                "Overlay anchor/offset is invalid; offsets must be finite and nonnegative." => (int)tools.bubbleAnchor < 0 || (int)tools.bubbleAnchor > 8 ? "tools.bubbleAnchor" : (int)tools.statsAnchor < 0 || (int)tools.statsAnchor > 8 ? "tools.statsAnchor" : !float.IsFinite(tools.bubbleOffset.x) || !float.IsFinite(tools.bubbleOffset.y) || tools.bubbleOffset.x < 0 || tools.bubbleOffset.y < 0 ? "tools.bubbleOffset" : "tools.statsOffset",
                _ => null
            };
        }

        private static void ScrollToField(InspectorProperty root, DebugProjectSettings settings, IMGUIContainer surface) {
            if (focusPath == null || SettingsFocus.Asset != settings || surface == null || Event.current.type != EventType.Repaint) return;
            if (focusPath.StartsWith("flags", StringComparison.Ordinal) != (surface == topSurface)) return;
            var property = root.Tree.GetPropertyAtUnityPath(focusPath);
            if (property == null || property.LastDrawnValueRect.height <= 0) return;
            ScrollTo(property.LastDrawnValueRect.position, surface);
            focusPath = null;
        }

        private static void ScrollTo(Vector2 position, IMGUIContainer surface) {
            var local = pageScroll.contentContainer.WorldToLocal(surface.LocalToWorld(position));
            pageScroll.verticalScroller.value = Mathf.Max(0, local.y - 32);
        }

        private static void Refresh() { presentation?.Invalidate(); layoutHash = null; builder?.MarkDirtyRepaint(); if (Event.current != null) RepaintUtility.Request(); }
        private static void Run(Action action) {
            try { action(); error = null; }
            catch (Exception exception) { error = exception.Message; }
            finally { Refresh(); }
        }

        internal static bool RemoveLayout(DebugProjectSettings settings, object container, Func<string, string, bool> confirm = null) {
            var layout = settings.tools.layout;
            var contents = new List<string>();
            var keys = new List<string>();
            var review = new List<(string label, string context, string detail)>();
            string title;
            Action remove;
            switch (container) {
                case DebugTab tab:
                    title = "tab " + tab.label;
                    foreach (var group in tab.groups) { contents.Add("Group: " + group.label); review.Add((group.label ?? "Unnamed", "group", group.id)); AddRows(group.rows); }
                    remove = () => layout.tabs.Remove(tab);
                    break;
                case DebugGroup group:
                    title = "group " + group.label;
                    AddRows(group.rows);
                    remove = () => layout.tabs.First(tab => tab.groups.Contains(group)).groups.Remove(group);
                    break;
                case DebugRow row:
                    var ownerGroup = layout.tabs.SelectMany(item => item.groups).FirstOrDefault(item => item.rows.Contains(row));
                    if (ownerGroup == null) throw new InvalidOperationException("The selected row no longer exists.");
                    title = "row " + (ownerGroup.rows.IndexOf(row) + 1) + " · " + ownerGroup.label;
                    keys.AddRange(row.elements);
                    remove = () => layout.tabs.SelectMany(tab => tab.groups).First(group => group.rows.Contains(row)).rows.Remove(row);
                    break;
                default: throw new ArgumentException("Unknown Debug layout container.", nameof(container));
            }
            var distinctKeys = keys.Distinct().ToList();
            var identity = container is DebugRow selected ? selected.id : title;
            if (distinctKeys.Count > 0) {
                review.Insert(0, ("Return to Others", distinctKeys.Count == 1 ? "1 tool" : distinctKeys.Count + " tools", identity));
            }
            foreach (var key in distinctKeys) {
                var element = DebugCatalog.Elements.FirstOrDefault(item => item.Key == key);
                var binding = layout.bindings.FirstOrDefault(item => item.key == key);
                var label = element?.Label ?? binding?.label ?? "Orphan";
                var source = element?.Source ?? binding?.source ?? "Unknown source";
                var detail = label + " · " + source + "\n" + key;
                contents.Add(detail);
                review.Add((label, element == null ? "orphan" : source, detail));
            }
            var message = "Remove " + title + "?\n" + distinctKeys.Count + " element(s) return to Others.\n" + string.Join("\n", contents);
            if (contents.Count > 0) {
                if (confirm == null) {
                    var guarded = DebugSettingsActions.Guard(settings, () => Run(() => RemoveLayout(settings, container, (_, _) => true)));
                    DebugSettingsActions.ConfirmRemoval("Remove Debug " + title, review, guarded);
                    return false;
                }
                if (!confirm("Remove Debug " + title + "?", message)) return false;
            }
            if (!layout.tabs.Contains(container as DebugTab) && !layout.tabs.SelectMany(tab => tab.groups).Contains(container as DebugGroup) && !layout.tabs.SelectMany(tab => tab.groups).SelectMany(group => group.rows).Contains(container as DebugRow)) throw new InvalidOperationException("Debug selection changed. Select the current container again.");
            Undo.RecordObject(settings, "Remove Debug " + title);
            remove(); EditorUtility.SetDirty(settings); DeferredSave.Request(settings);
            if (builder != null) Refresh(); else layoutHash = null;
            return true;

            void AddRows(IEnumerable<DebugRow> rows) {
                var number = 0;
                foreach (var row in rows) {
                    contents.Add("Row: " + row.id);
                    review.Add(("Row " + (++number), row.elements.Count == 1 ? "1 tool" : row.elements.Count + " tools", row.id));
                    keys.AddRange(row.elements);
                }
            }
        }

    }
    // Presentation only. Apply, Play, build and CLI keep their fresh compiler checks.
    internal sealed class DebugPageCache : IDisposable {
        internal sealed class Snapshot {
            internal string Hash, LayoutHash, UnappliedReason, GeneratedInputIssue;
            internal bool Applied;
            internal string[] Issues;
            internal List<(string From, string To)> Renames;
            internal readonly Dictionary<string, string> IssuePaths = new();
            internal readonly HashSet<string> LayoutIssues = new();
            internal readonly Dictionary<DebugFlag, bool?[]> States = new();
            internal bool? Status(DebugFlag flag, DebugBuildType type) => States.TryGetValue(flag, out var states) ? states[(int)type] : null;
        }
        private Snapshot snapshot;
        private DebugProjectSettings owner;
        private readonly List<(UnityEngine.Object Target, int Dirty)> watched = new();
        private byte[] inputContents;
        private double nextInputCheck;
        private DebugBuildType playType;
        private bool disposed;
        internal DebugPageCache() {
            EditorApplication.projectChanged += Invalidate;
            EditorApplication.hierarchyChanged += Invalidate;
            EditorApplication.update += Poll;
            EditorApplication.update += PollInput;
            EditorApplication.playModeStateChanged += PlayChanged;
            EditorUserBuildSettings.activeBuildTargetChanged += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
            ObjectChangeEvents.changesPublished += ObjectChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Dispose;
        }
        internal void Invalidate() { snapshot = null; }
        internal Snapshot Read(DebugProjectSettings settings) {
            if (disposed) throw new ObjectDisposedException(nameof(DebugPageCache));
            Poll();
            if (snapshot != null && ReferenceEquals(settings, owner)) return snapshot;
            snapshot = null;
            // Sample before rebuilding. A concurrent rewrite during compiler/rename
            // reads is still noticed by the next update, never accepted as baseline.
            inputContents = ReadInput();
            nextInputCheck = EditorApplication.timeSinceStartup + .25;
            var next = new Snapshot();
            watched.Clear();
            if (settings != null) {
                // CollectDependencies can omit unsaved panel/style references. Seed
                // these roots explicitly so transient and saved authoring agree.
                var roots = new UnityEngine.Object[] { settings, settings.tools.panel, settings.tools.style }.Where(item => item != null).ToArray();
                foreach (var dependency in roots.Concat(EditorUtility.CollectDependencies(roots)).Distinct())
                    if (dependency != null) watched.Add((dependency, EditorUtility.GetDirtyCount(dependency)));
                next.Hash = settings.Hash();
                next.LayoutHash = JsonUtility.ToJson(settings.tools.layout) + string.Join("|", DebugCatalog.Elements.Select(e => e.Key));
                next.LayoutIssues.UnionWith(settings.tools.layout.Validate());
                foreach (var flag in settings.flags) {
                    var states = new bool?[3];
                    foreach (var type in new[] { DebugBuildType.Final, DebugBuildType.Tester, DebugBuildType.Marketing }) {
                        try { states[(int)type] = DebugFlagCompiler.Translate(flag.condition, type).Result; }
                        catch (Exception) { states[(int)type] = null; }
                    }
                    next.States[flag] = states;
                }
            }
            next.Issues = DebugCompiler.Issues(settings).Distinct().ToArray();
            foreach (var message in next.Issues) next.IssuePaths[message] = settings == null ? null : DebugSettingsProvider.IssuePath(settings, message);
            next.Applied = DebugCompiler.IsApplied(settings);
            next.UnappliedReason = DebugCompiler.UnappliedReason(settings);
            next.Renames = ReadRenames(settings, out next.GeneratedInputIssue);
            if (next.GeneratedInputIssue != null) {
                next.Issues = next.Issues.Append(next.GeneratedInputIssue).ToArray();
                next.IssuePaths[next.GeneratedInputIssue] = "flags";
                next.Applied = false;
                next.UnappliedReason = next.GeneratedInputIssue;
            }
            owner = settings; playType = DebugPlaySettings.instance.selection;
            return snapshot = next;
        }
        // Display-only parser: the same seven-field flag records as DebugCompiler.Renames.
        // Reject malformed IDs explicitly; IO and unrelated failures still propagate.
        private static List<(string From, string To)> ReadRenames(DebugProjectSettings settings, out string issue) {
            issue = null;
            if (settings == null || !File.Exists(DebugCompiler.SharedInput)) return new();
            var lines = File.ReadAllLines(DebugCompiler.SharedInput);
            var old = new Dictionary<int, (string Key, int Line)>();
            for (var i = 0; i < lines.Length; ++i) {
                var fields = lines[i].Split('|');
                if (fields.Length != 7 || fields[0] != "F") continue;
                if (!int.TryParse(fields[1], out var id)) {
                    issue = DebugCompiler.SharedInput + ": line " + (i + 1) + ": flag ID '" + fields[1] + "' is not a 32-bit integer. Record: " + lines[i];
                    return new();
                }
                if (old.TryGetValue(id, out var previous)) {
                    issue = DebugCompiler.SharedInput + ": line " + (i + 1) + ": duplicate flag ID '" + fields[1] + "' (first at line " + previous.Line + "). Record: " + lines[i];
                    return new();
                }
                old.Add(id, (fields[2], i + 1));
            }
            return settings.flags.Where(flag => old.TryGetValue(flag.id, out var entry) && entry.Key != flag.key).Select(flag => (old[flag.id].Key, flag.key)).ToList();
        }
        // Repaint/scroll checks are in-memory. Only the existing Editor update
        // reads one exact generated-input file, at most four times per second.
        // Content equality catches preserved timestamps/lengths without recursive
        // Assets watches, directory handles, worker callbacks or watcher startup.
        private void Poll() {
            if (snapshot == null) return;
            if (playType != DebugPlaySettings.instance.selection || watched.Any(item => item.Target == null || EditorUtility.GetDirtyCount(item.Target) != item.Dirty)) Invalidate();
        }
        private void PollInput() {
            if (snapshot == null || EditorApplication.timeSinceStartup < nextInputCheck) return;
            nextInputCheck = EditorApplication.timeSinceStartup + .25;
            try {
                var contents = ReadInput();
                if (contents == null ? inputContents != null : inputContents == null || !contents.SequenceEqual(inputContents)) Invalidate();
            } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                // Do not keep a valid-looking snapshot after an unreadable input.
                // Fresh compiler/rename reads retain their existing error behavior.
                Invalidate();
            }
        }
        private static byte[] ReadInput() => File.Exists(DebugCompiler.SharedInput) ? File.ReadAllBytes(DebugCompiler.SharedInput) : null;
        private void PlayChanged(PlayModeStateChange _) { Invalidate(); }
        private void ObjectChanged(ref ObjectChangeEventStream _) { Invalidate(); }
        public void Dispose() {
            if (disposed) return;
            disposed = true;
            EditorApplication.projectChanged -= Invalidate;
            EditorApplication.hierarchyChanged -= Invalidate;
            EditorApplication.update -= Poll;
            EditorApplication.update -= PollInput;
            EditorApplication.playModeStateChanged -= PlayChanged;
            EditorUserBuildSettings.activeBuildTargetChanged -= Invalidate;
            Undo.undoRedoPerformed -= Invalidate;
            ObjectChangeEvents.changesPublished -= ObjectChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            snapshot = null; owner = null; inputContents = null; watched.Clear();
        }
    }

    [CustomEditor(typeof(DebugProjectSettings))]
    internal sealed class DebugSettingsInspector : UnityEditor.Editor {
        public override void OnInspectorGUI() { if (GUILayout.Button("Open Debug settings")) DebugSettingsProvider.Open(); }
    }
}