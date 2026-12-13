using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    internal static class DebugConsole {
        internal static VisualElement Create() {
            var root = new VisualElement(); root.AddToClassList("debug-console");
            var workspace = new VisualElement(); workspace.AddToClassList("debug-console-workspace"); root.Add(workspace);
            var inspector = new ScrollView { name = "debug-console-inspector", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            inspector.AddToClassList("debug-console-inspector"); workspace.Add(inspector);
            var search = new TextField("Search logs"); search.AddToClassList("debug-search"); inspector.Add(search);
            var filters = new VisualElement(); filters.AddToClassList("debug-console-filters"); inspector.Add(filters);
            var severity = new PopupField<string>("Severity", new List<string> { "All", "Log", "Warning", "Error", "Assert", "Exception" }, 0); severity.AddToClassList("debug-field"); filters.Add(severity);
            var collapse = new Toggle("Collapse"); collapse.AddToClassList("debug-field"); filters.Add(collapse);
            var dropped = new Label(); dropped.AddToClassList("debug-hint"); inspector.Add(dropped);
            var rows = new List<DebugLogEntry>();
            var details = new TextField { multiline = true, isReadOnly = true }; details.AddToClassList("debug-detail"); details.verticalScrollerVisibility = ScrollerVisibility.Auto;
            var disclosure = new Foldout { name = "debug-console-details", text = "Details", value = false }; disclosure.AddToClassList("debug-console-details"); disclosure.Add(details);
            var list = new ListView { itemsSource = rows, fixedItemHeight = 44, makeItem = () => { var label = new Label(); label.AddToClassList("debug-log-row"); return label; }, bindItem = (element, index) => {
                var entry = rows[index]; var label = (Label)element;
                label.text = entry.Type + ": " + entry.Message.Replace('\n', ' ').Replace('\r', ' ');
                label.tooltip = entry.Message;
                label.EnableInClassList("debug-log-warning", entry.Type is LogType.Warning);
                label.EnableInClassList("debug-log-error", entry.Type is LogType.Error or LogType.Assert or LogType.Exception);
            } };
            list.AddToClassList("debug-log-list");
            list.selectionChanged += values => { if (values.FirstOrDefault() is DebugLogEntry entry) { details.SetValueWithoutNotify(entry.Message + "\n" + entry.Stack); disclosure.value = true; } };
            var empty = new Label("No logs yet."); empty.AddToClassList("debug-empty"); inspector.Add(empty);
            inspector.Add(disclosure); workspace.Add(list);
            var actions = new VisualElement(); actions.AddToClassList("debug-actions"); actions.AddToClassList("debug-console-actions"); root.Add(actions);
            void Fit() {
                var available = root.contentRect.height;
                var actionHeight = actions.layout.height;
                if (!float.IsFinite(available) || available <= 0 || !float.IsFinite(actionHeight)) return;
                var workingHeight = Mathf.Max(0, available - actionHeight);
                // Short sheets put auxiliary content beside the list, never around it.
                var sideBySide = workingHeight < 320;
                root.EnableInClassList("debug-console-side", sideBySide);
                if (sideBySide) inspector.style.height = StyleKeyword.Auto;
                else {
                    var naturalHeight = inspector.contentContainer.layout.height;
                    if (float.IsFinite(naturalHeight)) inspector.style.height = Mathf.Min(naturalHeight, Mathf.Max(0, workingHeight - 88));
                }
            }
            root.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            actions.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            inspector.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            disclosure.RegisterValueChangedCallback(e => {
                if (e.target != disclosure) return;
                root.schedule.Execute(() => { Fit(); if (disclosure.value) inspector.ScrollTo(disclosure); });
            });
            inspector.RegisterCallback<FocusInEvent>(e => { if (e.target is VisualElement element && inspector.Contains(element)) inspector.ScrollTo(element); });
            string signature = null;
            actions.Add(DebugIcon.Create("debug-clear-logs", DebugIcon.Mark.Clear, "Clear logs", () => {
                DebugLogs.Buffer.Clear(); list.ClearSelection(); details.SetValueWithoutNotify(""); disclosure.value = false; Refresh();
            }));
            actions.Add(DebugIcon.Create("debug-copy-details", DebugIcon.Mark.Copy, "Copy details", () => GUIUtility.systemCopyBuffer = details.value));
            actions.Add(DebugIcon.Create("debug-export-logs", DebugIcon.Mark.Export, "Export logs", () => {
                try {
                    var path = Path.Combine(Application.persistentDataPath, "RiseOnDebug-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".log");
                    File.WriteAllText(path, DebugLogs.Buffer.Export()); details.SetValueWithoutNotify("Exported: " + path); disclosure.value = true;
                } catch (Exception error) { details.SetValueWithoutNotify("Export failed: " + error); disclosure.value = true; }
            }));
            void Refresh() {
                if (root.panel == null) return;
                for (var parent = root; parent != null; parent = parent.parent) if (!parent.visible || parent.resolvedStyle.display is DisplayStyle.None) return;
                var entries = DebugLogs.Buffer.Snapshot();
                var next = entries.Length + ":" + DebugLogs.Buffer.Dropped + ":" + (entries.Length > 0 ? entries[entries.Length - 1].Time.Ticks : 0) + ":" + search.value + ":" + severity.value + ":" + collapse.value;
                if (signature == next) return; signature = next;
                rows.Clear(); var seen = new HashSet<string>();
                foreach (var entry in entries) {
                    if (severity.value is not "All" && entry.Type.ToString() != severity.value || (entry.Message + entry.Stack).IndexOf(search.value ?? "", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (collapse.value && !seen.Add(entry.Type + entry.Message + entry.Stack)) continue;
                    rows.Add(entry);
                }
                dropped.text = "Dropped: " + DebugLogs.Buffer.Dropped + " · text bytes: " + DebugLogs.Buffer.TextBytes;
                empty.text = entries.Length is 0 ? "No logs yet." : "No logs match these filters.";
                empty.style.display = rows.Count is 0 ? DisplayStyle.Flex : DisplayStyle.None;
                list.RefreshItems();
            }
            root.schedule.Execute(Refresh).Every(250); return root;
        }
    }
}