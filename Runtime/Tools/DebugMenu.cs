using System;
using System.Collections.Generic;
using System.Linq;
using LitMotion;
using UnityEngine.UIElements.Experimental;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    internal static class DebugMenu {
        internal sealed class Sheet : VisualElement {
            internal Action<bool> LogKeyboardChanged;
            internal Toggle StatsToggle;
            internal TextField ToolSearch;
            internal Action ResetPreferences;
            private bool keyboard, console;
            private VisualElement editing;
            internal void TrackEditor(VisualElement target) {
                editing = target;
                if (keyboard) UpdateSearch();
            }
            internal void FinishEditing() {
                // Only dismiss the keyboard attached to the Debug sheet.
                TouchScreenKeyboard input = editing switch {
                    TextField text => text.touchScreenKeyboard,
                    IntegerField integer => integer.touchScreenKeyboard,
                    FloatField number => number.touchScreenKeyboard,
                    _ => null
                };
                if (input != null) input.active = false;
                if (focusController?.focusedElement is VisualElement focused && Contains(focused)) focused.Blur();
                editing = null;
            }
            internal void SetKeyboard(bool visible, float overlap) {
                style.marginBottom = overlap;
                keyboard = visible;
                UpdateSearch();
            }
            internal void SetConsole(bool active) {
                console = active;
                UpdateSearch();
            }
            private void UpdateSearch() {
                var field = editing;
                bool tools = keyboard && !console && field != null && Contains(field);
                var search = ToolSearch;
                if (search != null && !console && (tools || ClassListContains("debug-option-typing"))) search.style.display = tools && field != search ? DisplayStyle.None : DisplayStyle.Flex;
                EnableInClassList("debug-tool-typing", tools);
                EnableInClassList("debug-option-typing", tools && field.ClassListContains("debug-field"));
                if (tools && field.GetFirstAncestorOfType<ScrollView>() is { } scroll) {
                    scroll.schedule.Execute(() => {
                        if (keyboard && field == editing && scroll.contentContainer.Contains(field)) scroll.ScrollTo(field);
                    });
                }
                bool typing = keyboard && console;
                if (typing == ClassListContains("debug-log-typing")) return;
                EnableInClassList("debug-log-typing", typing);
                LogKeyboardChanged?.Invoke(typing);
            }
        }
        internal static Sheet Render(DebugLayout layout, bool preview, Action<string, VisualElement> placement = null, Action<string> selection = null, string initialSelection = null, Action repaint = null) {
            var root = new Sheet { name = "debug-menu" };
            root.AddToClassList("debug-menu");
            root.RegisterCallback<GeometryChangedEvent>(_ => {
                root.EnableInClassList("debug-narrow", root.resolvedStyle.width < 400);
                root.EnableInClassList("debug-short", root.parent != null && root.parent.resolvedStyle.height - root.resolvedStyle.marginBottom < 480);
            });
            var header = new VisualElement(); header.AddToClassList("debug-header");
            var title = new Label("Debug"); title.AddToClassList("debug-title"); header.Add(title);
            if (!preview) {
                // Player panels do not have the Editor's built-in tooltip window.
                var hint = new Label { name = "debug-control-hint", pickingMode = PickingMode.Ignore, enableRichText = false };
                hint.AddToClassList("debug-control-hint"); header.Add(hint);
                var close = DebugIcon.Create("debug-close", DebugIcon.Mark.Close, "Close Debug", DebugToolsSdk.Close);
                close.AddToClassList("debug-quiet"); header.Add(close);
                Button owner = null;
                void ShowHint(IEventHandler target) {
                    if (target is not Button button || !button.ClassListContains("debug-icon-button")) return;
                    owner = button;
                    hint.text = button.tooltip;
                }
                void HideHint(IEventHandler target) {
                    if (target != owner) return;
                    owner = null;
                    hint.text = string.Empty;
                }
                root.RegisterCallback<FocusInEvent>(e => ShowHint(e.target), TrickleDown.TrickleDown);
                root.RegisterCallback<FocusOutEvent>(e => HideHint(e.target), TrickleDown.TrickleDown);
                root.RegisterCallback<PointerOverEvent>(e => ShowHint(e.target), TrickleDown.TrickleDown);
                root.RegisterCallback<PointerOutEvent>(e => HideHint(e.target), TrickleDown.TrickleDown);
                root.RegisterCallback<PointerUpEvent>(e => { if (e.pointerType == UnityEngine.UIElements.PointerType.touch) HideHint(e.target); }, TrickleDown.TrickleDown);
                root.RegisterCallback<DetachFromPanelEvent>(e => HideHint(e.target), TrickleDown.TrickleDown);
            }
            root.Add(header);
            var search = root.ToolSearch = new TextField("Find tools") { name = "debug-tool-search", hideMobileInput = true };
            search.AddToClassList("debug-search"); root.Add(search);
            KeepLiveQuery(search);
            root.RegisterCallback<FocusInEvent>(e => {
                for (var field = e.target as VisualElement; field != null && field != root; field = field.parent) {
                    if (field is not (TextField or FloatField or IntegerField)) continue;
                    root.TrackEditor(field);
                    break;
                }
            }, TrickleDown.TrickleDown);
            var tabs = new ScrollView(ScrollViewMode.Horizontal); tabs.AddToClassList("debug-tabs"); root.Add(tabs);
            tabs.horizontalScrollerVisibility = ScrollerVisibility.Auto;
            tabs.horizontalScroller.AddToClassList("debug-tab-rail");
            tabs.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            var content = new VisualElement(); content.AddToClassList("debug-content"); root.Add(content);
            var elements = DebugCatalog.Elements.ToDictionary(e => e.Key);
            var views = new List<(Button button, VisualElement view)>();
            var groups = new List<Foldout>();
            var toolViews = new List<(VisualElement tools, Label empty, string message)>();
            var mounted = new Dictionary<string, VisualElement>();
            var remount = new Dictionary<string, Action<Action>>();
            MotionHandle tabMotion = default;
            ValueAnimation<float> previewMotion = null;
            string selectedId = null;
            var firstSelection = true;
            // Cover only the fragment of an offscreen tab. The real button underneath
            // remains clickable, focusable and measurable at its natural width.
            var leading = Edge(true);
            var trailing = Edge(false);
            VisualElement Edge(bool left) {
                var hint = new VisualElement { pickingMode = PickingMode.Ignore };
                hint.AddToClassList("debug-tab-edge");
                hint.Add(new DebugIcon(left ? DebugIcon.Mark.Left : DebugIcon.Mark.Right));
                if (left) hint.style.left = 0; else hint.style.right = 0;
                tabs.contentViewport.Add(hint);
                return hint;
            }
            void RefreshEdges(float offset) {
                var width = tabs.contentViewport.layout.width;
                if (!float.IsFinite(width) || width <= 0) return;
                float start = 0, end = 0;
                foreach (var entry in views) {
                    var rect = entry.button.layout;
                    if (rect.width >= width) continue;
                    var x = rect.xMin - offset;
                    var right = rect.xMax - offset;
                    if (x < -5 && right > 0) start = right;
                    if (right > width + 5 && x < width) end = width - x;
                }
                Show(leading, start);
                Show(trailing, end);

                static void Show(VisualElement hint, float span) {
                    hint.style.display = span > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                    if (span <= 0) return;
                    hint.style.width = Mathf.Ceil(span);
                    hint[0].style.display = span >= 14 ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }
            tabs.horizontalScroller.valueChanged += RefreshEdges;
            // A restored tab can start beyond the viewport. Wait for its measured bounds.
            Button selectedButton = null;
            IVisualElementScheduledItem reveal = null;
            void RevealSelection() {
                reveal?.Pause();
                reveal = tabs.schedule.Execute(() => {
                    if (selectedButton?.panel == null || !float.IsFinite(tabs.contentViewport.layout.width) || tabs.contentViewport.layout.width <= 0 || !float.IsFinite(selectedButton.worldBound.width) || selectedButton.worldBound.width <= 0) return;
                    tabs.ScrollTo(selectedButton);
                    RefreshEdges(tabs.horizontalScroller.value);
                });
            }
            tabs.contentViewport.RegisterCallback<GeometryChangedEvent>(e => {
                if (e.oldRect.width != e.newRect.width) RevealSelection();
            });
            tabs.contentContainer.RegisterCallback<GeometryChangedEvent>(e => {
                if (e.oldRect.width != e.newRect.width) RevealSelection();
            });
            root.RegisterCallback<DetachFromPanelEvent>(_ => { if (tabMotion.IsActive()) tabMotion.Cancel(); previewMotion?.OnCompleted(null); previewMotion?.Recycle(); previewMotion = null; });
            var pins = preview ? new HashSet<string>() : new HashSet<string>(DebugPrefs.Read(DebugPrefs.Key("pins"), "").Split('\n').Where(k => elements.ContainsKey(k)));
            VisualElement Element(string key) {
                if (!elements.TryGetValue(key, out var item)) return new Label("Orphan: " + key);
                if (mounted.TryGetValue(key, out var existing)) return existing;
                var cell = new VisualElement { name = key }; cell.AddToClassList("debug-cell"); cell.tooltip = item.Source + "\n" + item.Key;
                if (item.Kind is "Form" or "Element") cell.AddToClassList("debug-cell-wide");
                VisualElement widget = null;
                DebugWidgets.Status messageStatus = null;
                void ShowStatus(string message, bool failed = false, string details = null) {
                    if (widget != null || messageStatus == null) {
                        cell.Clear(); widget = null;
                        var label = new Label(item.Label); label.AddToClassList("debug-tool-label"); cell.Add(label);
                        messageStatus = new DebugWidgets.Status(); cell.Add(messageStatus);
                    }
                    messageStatus.Set(message, failed, details);
                }
                void Create() {
                    try {
                        var ready = preview ? DebugResult.Success() : item.Availability?.Invoke() ?? DebugResult.Success();
                        if (ready.Outcome is not DebugOutcome.Succeeded) { ShowStatus(ready.Message); return; }
                        if (widget != null) return;
                        cell.Clear(); messageStatus = null;
                        widget = item.Create(preview) ?? throw new InvalidOperationException("Custom factory returned null: " + key);
                        var heading = new VisualElement(); heading.AddToClassList("debug-tool-heading"); cell.Add(heading);
                        if (item.Kind is "Form" or "Element") {
                            var label = new Label(item.Label); label.AddToClassList("debug-tool-label"); heading.Add(label);
                            cell.Add(widget);
                        } else { widget.AddToClassList("debug-tool-main"); heading.Add(widget); }
                        if (!preview) {
                            var pin = DebugIcon.Create("debug-pin:" + key, DebugIcon.Mark.Pin, item.Label, null);
                            pin.AddToClassList("debug-quiet"); pin.AddToClassList("debug-pin");
                            DebugIcon.SetPinned(pin, pins.Contains(key), item.Label);
                            pin.clicked += () => {
                                if (!pins.Add(key)) pins.Remove(key);
                                DebugPrefs.Write(DebugPrefs.Key("pins"), string.Join("\n", pins));
                                DebugIcon.SetPinned(pin, pins.Contains(key), item.Label);
                                RenderPinned();
                            };
                            heading.Add(pin);
                        }
                    } catch (Exception error) { ShowStatus(error.Message, true, item.Key + "\n" + error); }
                }
                remount.Add(key, move => {
                    // A custom owner disposes on detach; never reattach its disposed content.
                    var rebuild = item.Kind is "Element" && cell.panel != null;
                    if (rebuild) { cell.Clear(); widget = null; messageStatus = null; }
                    move();
                    if (rebuild) Create();
                });
                Create();
                if (!preview) cell.schedule.Execute(Create).Every(250);
                placement?.Invoke(key, cell); mounted.Add(key, cell); return cell;
            }
            void Tab(string label, string id, Action<VisualElement> fill) {
                var view = new VisualElement { name = id }; view.AddToClassList("debug-tab-view"); content.Add(view);
                var icon = id switch {
                    "pinned" => DebugIcon.Mark.Pin, "console" => DebugIcon.Mark.Terminal,
                    "info" => DebugIcon.Mark.Info, _ => (DebugIcon.Mark?)null
                };
                var button = icon.HasValue
                    ? DebugIcon.Create("tab-button:" + id, icon.Value, label, () => Select(id))
                    : new Button(() => Select(id)) { name = "tab-button:" + id, text = label };
                button.AddToClassList("debug-tab"); tabs.Add(button); views.Add((button, view));
                if (id is "console") { fill(view); return; }
                var scroll = new ScrollView(); scroll.AddToClassList("debug-tools-scroll"); view.Add(scroll);
                scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                scroll.verticalScroller.AddToClassList("debug-tool-rail");
                fill(scroll.contentContainer);
                if (id is "info") return;
                var empty = new Label(); empty.AddToClassList("debug-empty"); scroll.Add(empty);
                toolViews.Add((scroll.contentContainer, empty, id is "pinned" ? "Pin tools to keep them here." : id is "others" ? "Every tool has a curated placement." : "No tools in this tab."));
            }
            void Select(string id) {
                if (selectedId == id) { RevealSelection(); return; }
                selectedId = id;
                root.SetConsole(id == "console");
                search.style.display = id is "console" or "info" ? DisplayStyle.None : DisplayStyle.Flex;
                foreach (var view in views) {
                    var selectedTab = view.view.name == id;
                    view.button.EnableInClassList("selected", selectedTab);
                    if (selectedTab) selectedButton = view.button;
                }
                RevealSelection();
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
                Filter();
            }
            if (!preview && DebugSdk.IsEnabled(DebugFeature.Commands)) Tab("Pinned", "pinned", v => { pinnedView = new VisualElement(); pinnedView.AddToClassList("debug-row"); v.Add(pinnedView); });
            Action addOthers = null;
            if (DebugSdk.IsEnabled(DebugFeature.Commands) || preview) {
                foreach (var tab in layout.tabs) Tab(tab.label, tab.id, view => {
                    foreach (var group in tab.groups) {
                        var foldout = new Foldout { name = group.id, text = group.label, value = preview || DebugPrefs.Read(DebugPrefs.Key("group:" + group.id), true) };
                        foldout.AddToClassList("debug-group"); groups.Add(foldout);
                        if (!preview) foldout.RegisterValueChangedCallback(e => {
                            if (e.target == foldout) DebugPrefs.Write(DebugPrefs.Key("group:" + group.id), e.newValue);
                        });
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
                        foldout.AddToClassList("debug-group"); groups.Add(foldout);
                        if (!preview) foldout.RegisterValueChangedCallback(e => {
                            if (e.target == foldout) DebugPrefs.Write(DebugPrefs.Key("category:" + group.Key), e.newValue);
                        });
                        view.Add(foldout);
                        var line = new VisualElement(); line.AddToClassList("debug-row"); foldout.Add(line);
                        foreach (var item in group) { var cell = Element(item.Key); if (preview) { var hint = new Label("New " + item.Kind); hint.AddToClassList("debug-hint"); cell.Insert(0, hint); } line.Add(cell); }
                    }
                });
            }
            if (!preview) {
                if (DebugSdk.IsEnabled(DebugFeature.Console)) Tab("Console", "console", view => view.Add(DebugConsole.Create(root)));
                Tab("Info", "info", view => {
                    view.AddToClassList("debug-info");
                    var info = new Label(DebugToolsSdk.BuildInfo); info.AddToClassList("debug-value"); view.Add(info);
                    if (DebugSdk.IsEnabled(DebugFeature.Performance)) { var toggle = root.StatsToggle = new Toggle("Stats HUD") { value = DebugToolsSdk.StatsVisible }; toggle.AddToClassList("debug-field"); toggle.RegisterValueChangedCallback(e => DebugToolsSdk.StatsVisible = e.newValue); view.Add(toggle); }
                    view.Add(DebugIcon.Create("debug-capture", DebugIcon.Mark.Capture, "Hide Debug tools for capture", () => DebugToolsSdk.SetCaptureMode(true), "Capture"));
                    view.Add(DebugIcon.Create("debug-reset-bubble", DebugIcon.Mark.Recenter, "Reset bubble position", DebugToolsSdk.ResetBubblePosition, "Reset bubble position"));
                    view.Add(DebugIcon.Create("debug-reset-preferences", DebugIcon.Mark.Reset, "Reset Debug preferences", () => { DebugPrefs.Reset(); root.ResetPreferences?.Invoke(); }, "Reset Debug preferences"));
                    foreach (var button in view.Children().OfType<Button>()) button.AddToClassList("debug-action");
                });
            }
            addOthers?.Invoke();
            if (!preview) RenderPinned();
            void Filter() {
                var query = search.value ?? "";
                foreach (var cell in mounted) cell.Value.style.display = elements[cell.Key].Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || layout.Category(elements[cell.Key]).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
                foreach (var group in groups) group.style.display = preview && query.Length is 0 || mounted.Values.Any(cell => group.Contains(cell) && cell.style.display.value != DisplayStyle.None) ? DisplayStyle.Flex : DisplayStyle.None;
                foreach (var view in toolViews) {
                    view.empty.text = string.IsNullOrWhiteSpace(query) ? view.message : "No matching tools in this tab.";
                    view.empty.style.display = mounted.Values.Any(cell => view.tools.Contains(cell) && cell.style.display.value != DisplayStyle.None) ? DisplayStyle.None : DisplayStyle.Flex;
                }
            }
            search.RegisterValueChangedCallback(_ => Filter());
            Filter();
            var selected = initialSelection ?? (preview ? layout.tabs.FirstOrDefault()?.id ?? "others" : DebugPrefs.Read(DebugPrefs.Key("tab"), layout.tabs.FirstOrDefault()?.id ?? "others"));
            Select(views.Any(v => v.view.name == selected) ? selected : views.FirstOrDefault().view?.name);
            return root;
        }

        internal static Func<string> KeepLiveQuery(TextField search) {
            // Back may restore the pre-focus value. A search is a live filter,
            // so preserve the last edit, including an intentional clear.
            string mobileQuery = null;
            search.RegisterCallback<InputEvent>(evt => {
                if (search.touchScreenKeyboard != null) mobileQuery = evt.newData;
            }, TrickleDown.TrickleDown);
            search.RegisterCallback<FocusOutEvent>(_ => {
                var query = mobileQuery;
                mobileQuery = null;
                if (query != null && query != search.value) search.value = query;
            });
            return () => mobileQuery ?? search.value;
        }
    }
}