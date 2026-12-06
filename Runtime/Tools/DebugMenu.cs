using System;
using System.Collections.Generic;
using System.Linq;
using LitMotion;
using UnityEngine.UIElements.Experimental;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    internal static class DebugMenu {
        internal static VisualElement Render(DebugLayout layout, bool preview, Action<string, VisualElement> placement = null, Action<string> selection = null, string initialSelection = null, Action repaint = null) {
            var root = new VisualElement { name = "debug-menu" };
            root.AddToClassList("debug-menu");
            var header = new VisualElement(); header.AddToClassList("debug-row");
            header.Add(new Label("Debug"));
            if (!preview) header.Add(new Button(DebugToolsSdk.Close) { text = "Close" });
            root.Add(header);
            var search = new TextField("Search"); root.Add(search);
            var tabs = new ScrollView(ScrollViewMode.Horizontal); tabs.AddToClassList("debug-tabs"); root.Add(tabs);
            var content = new ScrollView(); content.style.flexGrow = 1; root.Add(content);
            var elements = DebugCatalog.Elements.ToDictionary(e => e.Key);
            var views = new List<(Button button, VisualElement view)>();
            var mounted = new Dictionary<string, VisualElement>();
            var remount = new Dictionary<string, Action<Action>>();
            MotionHandle tabMotion = default;
            ValueAnimation<float> previewMotion = null;
            string selectedId = null;
            var firstSelection = true;
            root.RegisterCallback<DetachFromPanelEvent>(_ => { if (tabMotion.IsActive()) tabMotion.Cancel(); previewMotion?.OnCompleted(null); previewMotion?.Recycle(); previewMotion = null; });
            var pins = preview ? new HashSet<string>() : new HashSet<string>(DebugPrefs.Read(DebugPrefs.Key("pins"), "").Split('\n').Where(k => elements.ContainsKey(k)));
            VisualElement Element(string key) {
                if (!elements.TryGetValue(key, out var item)) return new Label("Orphan: " + key);
                if (mounted.TryGetValue(key, out var existing)) return existing;
                var cell = new VisualElement { name = key }; cell.AddToClassList("debug-cell"); cell.tooltip = item.Source + "\n" + item.Key;
                if (item.Kind is "Form" or "Element") cell.AddToClassList("debug-cell-wide");
                VisualElement widget = null;
                void Create() {
                    try {
                        var ready = preview ? DebugResult.Success() : item.Availability?.Invoke() ?? DebugResult.Success();
                        if (ready.Outcome is not DebugOutcome.Succeeded) { cell.Clear(); widget = null; cell.Add(new Label(item.Label + ": " + ready.Message)); return; }
                        if (widget != null) return;
                        cell.Clear();
                        widget = item.Create(preview) ?? throw new InvalidOperationException("Custom factory returned null: " + key);
                        cell.Add(widget);
                        if (!preview) {
                            var pin = new Button { text = pins.Contains(key) ? "Unpin" : "Pin" };
                            pin.clicked += () => {
                            if (!pins.Add(key)) pins.Remove(key);
                            DebugPrefs.Write(DebugPrefs.Key("pins"), string.Join("\n", pins));
                            pin.text = pins.Contains(key) ? "Unpin" : "Pin";
                            RenderPinned();
                            };
                            cell.Add(pin);
                        }
                    } catch (Exception error) { cell.Clear(); widget = null; cell.Add(new Label(item.Key + "\n" + error)); }
                }
                remount.Add(key, move => {
                    // A custom owner disposes on detach; never reattach its disposed content.
                    var rebuild = item.Kind is "Element" && cell.panel != null;
                    if (rebuild) { cell.Clear(); widget = null; }
                    move();
                    if (rebuild) Create();
                });
                Create();
                if (!preview) cell.schedule.Execute(Create).Every(250);
                placement?.Invoke(key, cell); mounted.Add(key, cell); return cell;
            }
            void Tab(string label, string id, Action<VisualElement> fill) {
                var view = new VisualElement { name = id }; content.Add(view);
                var button = new Button(() => Select(id)) { name = "tab-button:" + id, text = label }; tabs.Add(button); views.Add((button, view));
                fill(view);
            }
            void Select(string id) {
                if (selectedId == id) return;
                selectedId = id;
                foreach (var view in views) view.button.EnableInClassList("selected", view.view.name == id);
                if (!preview) DebugPrefs.Write(DebugPrefs.Key("tab"), id);
                selection?.Invoke(id);
                if (tabMotion.IsActive()) tabMotion.Cancel();
                previewMotion?.OnCompleted(null); previewMotion?.Recycle(); previewMotion = null;
                if (firstSelection) { firstSelection = false; ShowSelected(views, selectedId); return; }
                content.SetEnabled(false);
                content.pickingMode = PickingMode.Ignore;
                var opacity = content.resolvedStyle.opacity;
                (tabMotion, previewMotion) = Fade(preview, content, repaint, float.IsFinite(opacity) ? opacity : 1, 0, () => {
                    previewMotion = null;
                    ShowSelected(views, selectedId);
                    (tabMotion, previewMotion) = Fade(preview, content, repaint, 0, 1, () => { previewMotion = null; content.SetEnabled(true); content.pickingMode = PickingMode.Position; });
                });

                static void ShowSelected(List<(Button button, VisualElement view)> views, string selectedId) {
                    foreach (var view in views) view.view.style.display = view.view.name == selectedId ? DisplayStyle.Flex : DisplayStyle.None;
                }
                static (MotionHandle, ValueAnimation<float>) Fade(bool preview, VisualElement content, Action repaint, float from, float to, Action complete) {
                    if (preview) {
                        var animation = content.experimental.animation.Start(from, to, 150, (view, value) => { view.style.opacity = value; repaint?.Invoke(); }).KeepAlive();
                        animation.OnCompleted(() => { animation.Recycle(); complete(); });
                        return (default, animation);
                    } else {
                        return (LMotion.Create(from, to, .15f).WithScheduler(MotionScheduler.UpdateIgnoreTimeScale).WithOnComplete(complete).Bind(value => content.style.opacity = value), null);
                    }
                }
            }
            VisualElement pinnedView = null;
            void RenderPinned() {
                if (pinnedView == null) return;
                foreach (var item in mounted) if (!pins.Contains(item.Key) && item.Value.parent == pinnedView && item.Value.userData is VisualElement original) remount[item.Key](() => original.Add(item.Value));
                foreach (var key in pins) {
                    var cell = Element(key);
                    if (cell.parent != pinnedView) { cell.userData = cell.parent; remount[key](() => pinnedView.Add(cell)); }
                }
            }
            if (!preview && DebugSdk.IsEnabled(DebugFeature.Commands)) Tab("Pinned", "pinned", v => pinnedView = v);
            Action addOthers = null;
            if (DebugSdk.IsEnabled(DebugFeature.Commands) || preview) {
                foreach (var tab in layout.tabs) Tab(tab.label, tab.id, view => {
                    foreach (var group in tab.groups) {
                        var foldout = new Foldout { name = group.id, text = group.label, value = preview || DebugPrefs.Read(DebugPrefs.Key("group:" + group.id), true) };
                        if (!preview) foldout.RegisterValueChangedCallback(e => DebugPrefs.Write(DebugPrefs.Key("group:" + group.id), e.newValue));
                        view.Add(foldout);
                        foreach (var row in group.rows) {
                            var line = new VisualElement { name = row.id }; line.AddToClassList("debug-row"); foldout.Add(line);
                            foreach (var key in row.elements) line.Add(Element(key));
                        }
                    }
                });
                var placed = new HashSet<string>(layout.Placed);
                addOthers = () => Tab("Others", "others", view => {
                    foreach (var group in elements.Values.Where(e => !placed.Contains(e.Key)).OrderBy(e => layout.Category(e), StringComparer.Ordinal).ThenBy(e => e.Label, StringComparer.Ordinal).ThenBy(e => e.Key, StringComparer.Ordinal).GroupBy(e => layout.Category(e))) {
                        var foldout = new Foldout { text = group.Key, value = preview || DebugPrefs.Read(DebugPrefs.Key("category:" + group.Key), true) };
                        if (!preview) foldout.RegisterValueChangedCallback(e => DebugPrefs.Write(DebugPrefs.Key("category:" + group.Key), e.newValue));
                        view.Add(foldout);
                        foreach (var item in group) { var cell = Element(item.Key); if (preview) cell.Insert(0, new Label("New " + item.Kind)); foldout.Add(cell); }
                    }
                    if (view.childCount is 0) view.Add(new Label("Every element has a curated placement."));
                });
            }
            if (!preview) {
                if (DebugSdk.IsEnabled(DebugFeature.Console)) Tab("Console", "console", view => view.Add(DebugConsole.Create()));
                Tab("Info", "info", view => {
                    view.Add(new Label(DebugToolsSdk.BuildInfo));
                    if (DebugSdk.IsEnabled(DebugFeature.Performance)) { var toggle = new Toggle("Stats HUD") { value = DebugToolsSdk.StatsVisible }; toggle.RegisterValueChangedCallback(e => DebugToolsSdk.StatsVisible = e.newValue); view.Add(toggle); }
                    view.Add(new Button(() => DebugToolsSdk.SetCaptureMode(true)) { text = "Capture" });
                    view.Add(new Button(DebugToolsSdk.ResetBubblePosition) { text = "Reset bubble position" });
                    view.Add(new Button(DebugPrefs.Reset) { text = "Reset Debug preferences" });
                });
            }
            addOthers?.Invoke();
            if (!preview) RenderPinned();
            search.RegisterValueChangedCallback(e => {
                foreach (var cell in mounted) cell.Value.style.display = elements[cell.Key].Label.IndexOf(e.newValue, StringComparison.OrdinalIgnoreCase) >= 0 || layout.Category(elements[cell.Key]).IndexOf(e.newValue, StringComparison.OrdinalIgnoreCase) >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            });
            var selected = initialSelection ?? (preview ? layout.tabs.FirstOrDefault()?.id ?? "others" : DebugPrefs.Read(DebugPrefs.Key("tab"), layout.tabs.FirstOrDefault()?.id ?? "others"));
            Select(views.Any(v => v.view.name == selected) ? selected : views.FirstOrDefault().view?.name);
            return root;
        }
    }
}