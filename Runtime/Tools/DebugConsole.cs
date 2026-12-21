using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    internal static class DebugConsole {
        private sealed class Row : VisualElement {
            private readonly DebugIcon icon = new(DebugIcon.Mark.Info);
            private readonly Label message = new();
            private readonly Label time = new();
            private readonly Label repetitions = new();

            internal Row() {
                AddToClassList("debug-log-row");
                Add(icon);
                var body = new VisualElement(); body.AddToClassList("debug-log-body"); Add(body);
                message.AddToClassList("debug-log-message"); body.Add(message);
                time.AddToClassList("debug-log-time"); body.Add(time);
                repetitions.AddToClassList("debug-log-count"); Add(repetitions);
                foreach (var child in new VisualElement[] { body, time, message, repetitions }) child.pickingMode = PickingMode.Ignore;
            }

            internal void Bind(DebugLogRow row, int index) {
                var entry = row.Entry;
                var warning = entry.Type == LogType.Warning;
                var error = entry.Type is LogType.Error or LogType.Exception or LogType.Assert;
                icon.Shape = error ? DebugIcon.Mark.Error : warning ? DebugIcon.Mark.Warning : DebugIcon.Mark.Info;
                EnableInClassList("debug-log-warning", warning);
                EnableInClassList("debug-log-error", error);
                EnableInClassList("debug-log-alt", (index & 1) != 0);
                message.enableRichText = false;
                message.text = row.Summary;
                time.text = entry.Time.ToLocalTime().ToString("HH:mm:ss.fff") + "   " + entry.Type;
                repetitions.style.display = row.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
                repetitions.text = row.Count > 1 ? "×" + row.Count : "";
                tooltip = entry.Message;
            }
        }

        internal static VisualElement Create(DebugMenu.Sheet sheet = null) {
            var root = new VisualElement(); root.AddToClassList("debug-console");
            var workspace = new VisualElement(); workspace.AddToClassList("debug-console-workspace"); root.Add(workspace);
            var inspector = new ScrollView { name = "debug-console-inspector", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            inspector.AddToClassList("debug-console-inspector"); workspace.Add(inspector);
            var toolbar = new VisualElement(); toolbar.AddToClassList("debug-log-tools"); inspector.Add(toolbar);
            var search = new TextField { name = "debug-log-search", hideMobileInput = true };
            var readQuery = DebugMenu.KeepLiveQuery(search);
            void FinishSearch() {
                var keyboard = search.touchScreenKeyboard;
                if (keyboard != null) keyboard.active = false;
                search.Blur();
            }
            search.textEdition.placeholder = "Search logs and stack";
            search.AddToClassList("debug-search"); toolbar.Add(search);
            var view = new DebugLogView();
            bool collapse = false, follow = true;
            long selected = 0;
            var list = new ListView {
                name = "debug-log-list", itemsSource = view.Rows, fixedItemHeight = 48, selectionType = SelectionType.Single,
                makeItem = () => new Row(), bindItem = (element, index) => ((Row)element).Bind(view.Rows[index], index)
            };
            list.AddToClassList("debug-log-list"); workspace.Add(list);
            var scroll = list.Q<ScrollView>();
            var merge = DebugIcon.Create("debug-log-collapse", DebugIcon.Mark.Collapse, "Group identical logs", null);
            var tail = DebugIcon.Create("debug-log-follow", DebugIcon.Mark.Follow, "Follow latest logs", null);
            toolbar.Add(merge); toolbar.Add(tail);
            var done = DebugIcon.Create("debug-log-done", DebugIcon.Mark.Check, "Finish search", FinishSearch);
            done.AddToClassList("debug-log-done"); toolbar.Add(done);
            var filters = new VisualElement(); filters.AddToClassList("debug-console-filters"); inspector.Add(filters);
            var severity = new PopupField<string>("Severity", new List<string> { "All", "Log", "Warning", "Errors", "Error", "Assert", "Exception" }, 0);
            severity.name = "debug-log-severity"; severity.AddToClassList("debug-field"); filters.Add(severity);
            var info = Counter("Log", DebugIcon.Mark.Info, "info");
            var warning = Counter("Warning", DebugIcon.Mark.Warning, "warning");
            var error = Counter("Errors", DebugIcon.Mark.Error, "error");
            var status = new Label { name = "debug-log-status", enableRichText = false };
            status.AddToClassList("debug-hint"); status.style.display = DisplayStyle.None; inspector.Add(status);
            var copyPath = new Button { name = "debug-export-path", text = "Exported · Copy path" };
            copyPath.AddToClassList("debug-action");
            copyPath.style.display = DisplayStyle.None;
            copyPath.clicked += () => {
                GUIUtility.systemCopyBuffer = copyPath.tooltip;
                copyPath.text = "Path copied";
            };
            inspector.Add(copyPath);
            var dropped = new Label { name = "debug-log-dropped" };
            dropped.AddToClassList("debug-hint"); dropped.style.display = DisplayStyle.None; inspector.Add(dropped);
            var empty = new Label("No logs yet."); empty.AddToClassList("debug-empty"); workspace.Add(empty);
            var disclosure = new Foldout { name = "debug-console-details", text = "Details", value = false };
            disclosure.AddToClassList("debug-console-details"); disclosure.style.display = DisplayStyle.None;
            var details = new TextField { multiline = true, isReadOnly = true, name = "debug-log-text" };
            details.AddToClassList("debug-detail"); details.verticalScrollerVisibility = ScrollerVisibility.Auto;
            disclosure.Add(details); root.Add(disclosure);
            var actions = new VisualElement(); actions.AddToClassList("debug-actions"); actions.AddToClassList("debug-console-actions"); root.Add(actions);
            var copy = DebugIcon.Create("debug-copy-details", DebugIcon.Mark.Copy, "Copy details", () => GUIUtility.systemCopyBuffer = details.value);
            copy.SetEnabled(false);
            var clear = DebugIcon.Create("debug-clear-logs", DebugIcon.Mark.Clear, "Clear logs", () => {
                DebugLogs.Buffer.Clear(); SetFollow(true); Deselect();
                status.style.display = copyPath.style.display = DisplayStyle.None;
                Refresh();
            });
            var export = DebugIcon.Create("debug-export-logs", DebugIcon.Mark.Export, "Export logs", () => {
                try {
                    var path = Path.Combine(Application.persistentDataPath, "RiseOnDebug-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".log");
                    File.WriteAllText(path, DebugLogs.Buffer.Export());
                    status.style.display = DisplayStyle.None;
                    copyPath.tooltip = path;
                    copyPath.text = "Exported · Copy path";
                    copyPath.style.display = DisplayStyle.Flex;
                    inspector.schedule.Execute(() => inspector.ScrollTo(copyPath));
                } catch (Exception ex) {
                    copyPath.style.display = DisplayStyle.None;
                    status.text = "Export failed: " + ex.Message;
                    status.style.display = DisplayStyle.Flex;
                }
            });
            actions.Add(clear); actions.Add(copy); actions.Add(export);

            bool typing = false;
            if (sheet != null) sheet.LogKeyboardChanged = visible => {
                typing = visible;
                // Keep the focused TextField mounted. Never reparent it or clear
                // selection when Android animates the IME through a height breakpoint.
                inspector.verticalScrollerVisibility = visible ? ScrollerVisibility.Hidden : ScrollerVisibility.Auto;
                disclosure.style.display = !visible && selected != 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (visible) {
                    root.RemoveFromClassList("debug-console-side");
                    root.RemoveFromClassList("debug-wrap-filters");
                    inspector.style.height = 44;
                    inspector.scrollOffset = Vector2.zero;
                } else {
                    inspector.style.height = StyleKeyword.Auto;
                    root.schedule.Execute(Fit);
                }
            };
            void Fit() {
                if (typing) return;
                var available = root.contentRect.height - actions.layout.height;
                if (!float.IsFinite(available) || available <= 0) return;
                bool side = available < 240 || (available < 320 && root.contentRect.width >= 400);
                root.EnableInClassList("debug-console-side", side);
                root.EnableInClassList("debug-compact-details", available < 320);
                root.EnableInClassList("debug-wrap-filters", side && root.contentRect.width < 520);
                if (side != inspector.Contains(disclosure)) {
                    if (side) inspector.Add(disclosure);
                    else root.Insert(1, disclosure);
                }
                if (side) inspector.style.height = StyleKeyword.Auto;
                else {
                    var natural = inspector.contentContainer.layout.height;
                    if (float.IsFinite(natural)) inspector.style.height = Mathf.Min(natural, Mathf.Max(0, available - (available < 320 ? 172 : 224)));
                }
            }
            void ScheduleFit(GeometryChangedEvent _) => root.schedule.Execute(Fit);
            root.RegisterCallback<GeometryChangedEvent>(ScheduleFit);
            actions.RegisterCallback<GeometryChangedEvent>(ScheduleFit);
            inspector.contentContainer.RegisterCallback<GeometryChangedEvent>(ScheduleFit);
            disclosure.RegisterValueChangedCallback(e => {
                if (e.target == disclosure && e.newValue) inspector.schedule.Execute(() => {
                    if (inspector.contentContainer.Contains(disclosure)) inspector.ScrollTo(disclosure);
                });
            });
            inspector.RegisterCallback<FocusInEvent>(e => {
                var content = inspector.contentContainer;
                if (e.target is VisualElement element && element != content && content.Contains(element)) inspector.ScrollTo(element);
            });
            Button Counter(string filter, DebugIcon.Mark shape, string type) {
                var button = DebugIcon.Create("debug-filter-" + type, shape, filter, () => severity.value = severity.value == filter ? "All" : filter);
                button.AddToClassList("debug-log-counter"); button.AddToClassList("debug-log-" + type);
                var count = new Label("0") { pickingMode = PickingMode.Ignore }; button.Add(count);
                filters.Add(button); return button;
            }
            void UpdateCounter(Button button, int count, bool active) {
                button.EnableInClassList("debug-log-on", active);
                button.Q<Label>().text = count.ToString();
            }
            void SetFollow(bool enabled) {
                follow = enabled;
                tail.EnableInClassList("debug-log-on", enabled);
                tail.tooltip = enabled ? "Pause auto-scroll" : "Follow latest logs";
            }
            void ScrollToLatest() {
                if (follow && view.Rows.Count > 0) list.ScrollToItem(-1);
            }
            void ToggleFollow() {
                SetFollow(!follow);
                if (follow) { Deselect(); ScrollToLatest(); }
            }
            void ToggleCollapse() {
                collapse = !collapse;
                merge.EnableInClassList("debug-log-on", collapse);
                merge.tooltip = collapse ? "Show individual logs" : "Group identical logs";
                Refresh();
            }
            void Deselect() {
                selected = 0;
                list.SetSelectionWithoutNotify(Array.Empty<int>());
                details.SetValueWithoutNotify(""); disclosure.value = false; disclosure.style.display = DisplayStyle.None; copy.SetEnabled(false);
            }
            void Select(DebugLogRow row) {
                var entry = row.Entry;
                selected = entry.Id; SetFollow(false);
                disclosure.text = entry.Type + "   " + entry.Time.ToLocalTime().ToString("HH:mm:ss.fff");
                details.SetValueWithoutNotify(string.IsNullOrEmpty(entry.Stack) ? entry.Message : entry.Message + "\n\n" + entry.Stack);
                disclosure.style.display = typing ? DisplayStyle.None : DisplayStyle.Flex;
                disclosure.value = true; copy.SetEnabled(true);
                if (typing) FinishSearch();
            }
            list.selectionChanged += values => {
                if (values.FirstOrDefault() is DebugLogRow row) Select(row);
                else if (selected != 0) Deselect();
            };
            list.RegisterCallback<WheelEvent>(e => { if (e.delta.y < 0) SetFollow(false); }, TrickleDown.TrickleDown);
            if (scroll != null) {
                scroll.verticalScroller.RegisterCallback<PointerDownEvent>(_ => SetFollow(false), TrickleDown.TrickleDown);
                scroll.RegisterCallback<KeyDownEvent>(e => {
                    if (e.keyCode is KeyCode.PageUp or KeyCode.Home or KeyCode.UpArrow) SetFollow(false);
                }, TrickleDown.TrickleDown);
                scroll.RegisterCallback<PointerMoveEvent>(e => {
                    if (e.pressedButtons != 0 && Mathf.Abs(e.deltaPosition.y) > .5f) SetFollow(false);
                }, TrickleDown.TrickleDown);
            }
            void Refresh() {
                var buffer = DebugLogs.Buffer;
                if (root.panel == null || buffer == null) return;
                for (var parent = root; parent != null; parent = parent.parent)
                    if (!parent.visible || parent.resolvedStyle.display == DisplayStyle.None) return;
                float offset = !follow && scroll != null ? scroll.scrollOffset.y : 0;
                int top = Mathf.FloorToInt(offset / list.fixedItemHeight);
                long anchor = offset > 0 && top >= 0 && top < view.Rows.Count ? view.Rows[top].Entry.Id : 0;
                var rowsVersion = view.RowsVersion;
                var query = readQuery();
                if (!view.Refresh(buffer, query, severity.value, collapse)) return;
                bool rowsChanged = rowsVersion != view.RowsVersion;
                if (rowsChanged) {
                    var match = selected == 0 ? -1 : view.IndexOf(selected);
                    if (match < 0 && selected != 0) Deselect();
                    if (match >= 0) list.SetSelectionWithoutNotify(new[] { match });
                    list.RefreshItems();
                    if (anchor != 0) {
                        int row = view.IndexOf(anchor);
                        float y = row < 0 ? 0 : offset + (row - top) * list.fixedItemHeight;
                        scroll.scrollOffset = new Vector2(scroll.scrollOffset.x, Mathf.Max(0, y));
                    }
                }
                var filter = severity.value;
                UpdateCounter(info, view.InfoCount, filter == "Log");
                UpdateCounter(warning, view.WarningCount, filter == "Warning");
                UpdateCounter(error, view.ErrorCount, filter is "Errors" or "Error" or "Assert" or "Exception");
                long omitted = buffer.Dropped;
                dropped.style.display = omitted > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (omitted > 0) dropped.text = "Dropped " + omitted + " older logs";
                empty.text = (view.InfoCount + view.WarningCount + view.ErrorCount == 0 && string.IsNullOrEmpty(query))
                    ? "No logs yet." : "No matching logs.";
                empty.style.display = view.Rows.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                list.style.display = view.Rows.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
                if (follow && rowsChanged) list.schedule.Execute(ScrollToLatest);
            }
            merge.clicked += ToggleCollapse; tail.clicked += ToggleFollow;
            SetFollow(true);
            search.RegisterValueChangedCallback(_ => Refresh());
            severity.RegisterValueChangedCallback(_ => Refresh());
            root.schedule.Execute(Refresh).Every(200);
            return root;
        }
    }
}