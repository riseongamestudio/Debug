using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    internal enum DebugAnchor { TopLeft, TopCenter, TopRight, MiddleLeft, MiddleCenter, MiddleRight, BottomLeft, BottomCenter, BottomRight }

    [Serializable] internal sealed class DebugRow { public string id = Guid.NewGuid().ToString("N"); public int columns; public List<string> elements = new(); }
    [Serializable] internal sealed class DebugGroup { public string id = Guid.NewGuid().ToString("N"); public string label = "Group"; public List<DebugRow> rows = new(); }
    [Serializable] internal sealed class DebugBinding { public string key, label, source, category; }
    [Serializable] internal sealed class DebugLayout {
        public int appliedVersion;
        public List<DebugGroup> groups = new();
        public List<DebugBinding> bindings = new();
        internal void Remember(string key, string label, string source, string category) {
            var binding = bindings.FirstOrDefault(b => b.key == key);
            if (binding == null) { binding = new DebugBinding { key = key }; bindings.Add(binding); }
            binding.label = label; binding.source = source; binding.category = category;
        }
        internal string Category(DebugElementInfo element) {
            if (element.Category != null) return element.Category;
            var category = bindings.FirstOrDefault(b => b.key == element.Key)?.category;
            if (string.IsNullOrWhiteSpace(category)) throw new InvalidOperationException("Debug category is missing for " + element.Key + ". " + (appliedVersion is 0 ? DebugApply.OlderSettings : DebugApply.Required));
            return category;
        }
        internal IEnumerable<string> Placed => groups.SelectMany(g => g.rows).SelectMany(r => r.elements);
        internal void Move(string key, DebugRow row, int index = -1) {
            // The supplied index is a drop-before position in the original row.
            if (row != null && index >= 0) index -= row.elements.Take(index).Count(e => e == key);
            foreach (var existing in groups.SelectMany(g => g.rows)) existing.elements.RemoveAll(e => e == key);
            if (row != null) row.elements.Insert(index < 0 ? row.elements.Count : Math.Min(index, row.elements.Count), key);
        }
        internal string[] Validate() {
            var ids = groups.Select(g => g.id).Concat(groups.SelectMany(g => g.rows).Select(r => r.id)).ToArray();
            var issues = new List<string>();
            if (ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct().Count() != ids.Length) issues.Add("Menu group/row IDs must be unique and nonempty.");
            if (groups.SelectMany(g => g.rows).Any(r => r.columns is < 0 or > 4)) issues.Add("Button columns must be Auto (0) or 1 to 4.");
            if (Placed.Distinct().Count() != Placed.Count()) issues.Add("Each element can have only one curated placement.");
            if (groups.Any(g => string.IsNullOrWhiteSpace(g.label)) || ids.Any(id => id is "game" or "others" or "info" or "console" or "pinned")) issues.Add("Groups need nonempty labels. Group and row IDs must not use reserved tab names.");
            return issues.ToArray();
        }
    }
    [Serializable] internal sealed class DebugToolsConfig {
        internal const string SortingOrderIssue = "Debug sorting order must be 20000–29999.";
        public DebugLayout layout = new();
        public bool showVisibilityToggle = true;
        public int sortingOrder = 25000;
        public DebugAnchor bubbleAnchor = DebugAnchor.MiddleLeft;
        public DebugAnchor statsAnchor = DebugAnchor.TopRight;
        public Vector2 bubbleOffset = new(6, 0);
        public Vector2 statsOffset = new(4, 4);
        public int logEntries = 500;
        public int logTextBytes = 1024 * 1024;
        public int logEntryBytes = 8192;
        public float statsInterval = 0.25f;
        public int gestureTaps = 3;
        public float gestureInterval = 0.75f;
        public float gestureSize = 80;
        [HideInInspector] public PanelSettings panel;
        [HideInInspector] public StyleSheet style;
        internal string[] Validate() {
            var issues = new List<string>(layout.Validate());
            if (sortingOrder < 20000 || sortingOrder > 29999) issues.Add(SortingOrderIssue);
            if (logEntries < 1 || logTextBytes < 128 || logEntryBytes < 64 || logEntryBytes > logTextBytes) issues.Add("Log entries/text/per-entry budgets are invalid.");
            if (!float.IsFinite(statsInterval) || statsInterval <= 0) issues.Add("Stats interval must be positive and finite.");
            if (gestureTaps < 2 || !float.IsFinite(gestureInterval) || gestureInterval <= 0 || !float.IsFinite(gestureSize) || gestureSize <= 0) issues.Add("Recovery gesture requires at least two taps, positive interval and size.");
            if ((int)bubbleAnchor < 0 || (int)bubbleAnchor > 8 || (int)statsAnchor < 0 || (int)statsAnchor > 8 || !float.IsFinite(bubbleOffset.x) || !float.IsFinite(bubbleOffset.y) || !float.IsFinite(statsOffset.x) || !float.IsFinite(statsOffset.y) || bubbleOffset.x < 0 || bubbleOffset.y < 0 || statsOffset.x < 0 || statsOffset.y < 0) issues.Add("Overlay anchor/offset is invalid; offsets must be finite and nonnegative.");
            return issues.ToArray();
        }
    }
}