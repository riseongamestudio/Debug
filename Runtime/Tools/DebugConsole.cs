using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    internal static class DebugConsole {
        internal static VisualElement Create() {
            var root = new VisualElement(); root.style.flexGrow = 1;
            var search = new TextField("Search"); root.Add(search);
            var severity = new PopupField<string>("Severity", new List<string> { "All", "Log", "Warning", "Error", "Assert", "Exception" }, 0); root.Add(severity);
            var collapse = new Toggle("Collapse"); root.Add(collapse);
            var dropped = new Label(); root.Add(dropped);
            var rows = new List<DebugLogEntry>(); var details = new TextField("Details") { multiline = true, isReadOnly = true }; details.style.maxHeight = 180;
            var list = new ListView { itemsSource = rows, fixedItemHeight = 26, makeItem = () => new Label(), bindItem = (element, index) => ((Label)element).text = rows[index].Type + ": " + rows[index].Message.Replace('\n', ' ') };
            list.style.minHeight = 160; list.style.flexGrow = 1;
            list.selectionChanged += values => { if (values.FirstOrDefault() is DebugLogEntry entry) details.value = entry.Message + "\n" + entry.Stack; };
            root.Add(list); root.Add(details);
            var actions = new VisualElement(); actions.AddToClassList("debug-row"); root.Add(actions);
            string signature = null;
            actions.Add(new Button(() => { DebugLogs.Buffer.Clear(); Refresh(); }) { text = "Clear" });
            actions.Add(new Button(() => GUIUtility.systemCopyBuffer = details.value) { text = "Copy details" });
            actions.Add(new Button(() => {
                try {
                    var path = Path.Combine(Application.persistentDataPath, "RiseOnDebug-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".log");
                    File.WriteAllText(path, DebugLogs.Buffer.Export()); details.value = "Exported: " + path;
                } catch (Exception error) { details.value = "Export failed: " + error; }
            }) { text = "Export logs" });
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
                list.RefreshItems();
            }
            root.schedule.Execute(Refresh).Every(250); return root;
        }
    }
}