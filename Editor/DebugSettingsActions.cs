using System;
using System.Collections.Generic;
using RiseOn.Utils.Editor.SearchWindow;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Debug.Editor {
    // A choice may outlive the page. Authority belongs to the reviewed object and content,
    // never to the current static page fields or to an asset subsequently found at its path.
    internal static class DebugSettingsActions {
        internal static Action Guard(DebugProjectSettings owner, Action action, Func<DebugProjectSettings> current = null) {
            var reviewed = owner.Hash();
            var resolved = false;
            return () => {
                if (resolved) return;
                if (owner == null || (current ?? DebugProjectSettings.Find)() != owner || owner.Hash() != reviewed) {
                    throw new InvalidOperationException("Debug settings changed while the choice was open. Review the current settings and try again. Unapplied edits were retained.");
                }
                resolved = true; action();
            };
        }

        internal static void Confirm(string title, string disclosure, string accept, Action action) {
            var choices = new List<SearchChoice<int>>();
            // Each affected item is a scrollable, nonselectable disclosure row. Paths are
            // literal content here, not folders; tooltips retain the complete original line.
            foreach (var line in disclosure.Split('\n')) {
                if (string.IsNullOrWhiteSpace(line)) continue;
                choices.Add(new SearchChoice<int>(line.Replace('/', '\u2215'), -1, "Review", tooltip: line));
            }
            Open(title, choices, accept, action);
        }

        internal static void ConfirmLeave(Action apply, Action discard) {
            var choices = new List<SearchChoice<int>> {
                new(DebugApply.Label, 1, tooltip: "Generate every build type and save tool settings.") { SecondaryLabel = "All builds" },
                new("Discard authoring edits", 2, tooltip: "Restore settings from this visit. Refactored scripts stay as edited.") { SecondaryLabel = "Script edits stay" },
                new("Cancel", 0, tooltip: "Keep these edits without applying them.") { SecondaryLabel = "Keep edits" }
            };
            Show("Unapplied flags and tools", choices, apply, discard, false);
        }

        internal static void ConfirmRemoval(string title, List<(string label, string context, string detail)> items, Action remove) {
            var choices = new List<SearchChoice<int>>();
            foreach (var item in items) {
                // A disabled choice shows its context in parentheses. Preserve full identifiers on hover.
                var label = item.label.Replace('/', '\u2215').Replace('\n', ' ').Replace('\r', ' ');
                choices.Add(new SearchChoice<int>(label, -1, item.context, tooltip: item.detail));
            }
            Open(title, choices, "Remove", remove);
        }

        private static void Open(string title, List<SearchChoice<int>> choices, string accept, Action action) {
            choices.Add(new SearchChoice<int>(accept, 1));
            choices.Add(new SearchChoice<int>("Cancel", 0));
            Show(title, choices, action, null, Event.current != null);
        }

        private static void Show(string title, List<SearchChoice<int>> choices, Action action, Action alternate, bool inPage) {
            var anchor = inPage ? GUILayoutUtility.GetLastRect() : new Rect(0, 0, 380, 1);
            anchor.width = Mathf.Max(anchor.width, 380);
            var window = ChoiceSearchWindow.Open(anchor, title, choices, picked => {
                try { Resolve(picked, action, alternate); }
                catch (Exception error) { UnityEngine.Debug.LogException(error); }
            }, mode: inPage ? SearchWindowMode.DropDown : SearchWindowMode.Window, search: false);
            if (!inPage) Center(window);
        }

        internal static void Center(EditorWindow window) {
            if (window == null) return;
            var bounds = EditorGUIUtility.GetMainWindowPosition();
            var rect = window.position;
            if (bounds.width < rect.width || bounds.height < rect.height) return;
            rect.center = bounds.center;
            window.position = rect;
        }

        internal static void Resolve(int picked, Action accept, Action alternate = null) {
            if (picked == 1) accept();
            else if (picked == 2) alternate?.Invoke();
        }
    }
}