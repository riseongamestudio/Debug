using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiseOn.Debug.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Debug.Tests {
    public class DebugReviewEditorTests {
        [TestCase("A", "B", "A,B,C")]
        [TestCase("A", "C", "B,A,C")]
        [TestCase("C", "A", "C,A,B")]
        [TestCase("B", "B", "A,B,C")]
        [TestCase("C", "C", "A,B,C")]
        public void DropBeforeUsesDestinationBeforeRemovingSource(string source, string before, string expected) {
            var row = new DebugRow { elements = new() { "A", "B", "C" } };
            var layout = new DebugLayout { groups = new() { new DebugGroup { rows = new() { row } } } };
            layout.Move(source, row, row.elements.IndexOf(before));
            Assert.That(row.elements, Is.EqualTo(expected.Split(','))); Assert.That(layout.Validate(), Is.Empty);
        }

        [Test] public void DropAcrossRowsAndAtEndKeepsOnePlacement() {
            var source = new DebugRow { elements = new() { "A", "B" } }; var target = new DebugRow { elements = new() { "C", "D" } };
            var layout = new DebugLayout { groups = new() { new DebugGroup { rows = new() { source, target } } } };
            layout.Move("A", target, target.elements.IndexOf("D"));
            Assert.That(target.elements, Is.EqualTo(new[] { "C", "A", "D" }));
            layout.Move("C", target); Assert.That(target.elements, Is.EqualTo(new[] { "A", "D", "C" }));
            Assert.That(source.elements, Is.EqualTo(new[] { "B" })); Assert.That(layout.Validate(), Is.Empty);
        }

        [Test] public void GameAuthoringStoresGroupsAndButtonColumnsWithoutAuthorableTabs() {
            var row = new DebugRow { columns = 3, elements = new() { "Game.Tool" } };
            var group = new DebugGroup { label = "Game controls", rows = new() { row } };
            var layout = new DebugLayout { groups = new() { group } };
            var restored = JsonUtility.FromJson<DebugLayout>(JsonUtility.ToJson(layout));
            Assert.That(restored.groups.Single().id, Is.EqualTo(group.id));
            Assert.That(restored.groups.Single().rows.Single().id, Is.EqualTo(row.id));
            Assert.That(restored.groups.Single().rows.Single().columns, Is.EqualTo(3));
            Assert.That(restored.Placed, Is.EqualTo(new[] { "Game.Tool" }));
            Assert.That(typeof(DebugLayout).GetField("tabs"), Is.Null);
            Assert.That(typeof(DebugLayout).Assembly.GetType("RiseOn.Debug.DebugTab"), Is.Null);
            Assert.That(restored.Validate(), Is.Empty);
        }

        [Test] public void DropAcrossGameGroupsRetainsBindingsAndOnePlacement() {
            var source = new DebugRow { elements = new() { "Game.Tool" } }; var target = new DebugRow();
            var layout = new DebugLayout { groups = new() { new DebugGroup { rows = new() { source } }, new DebugGroup { rows = new() { target } } } };
            layout.Remember("Game.Tool", "Remembered tool", "Game assembly", "Game");
            layout.Move("Game.Tool", target);
            Assert.That(source.elements, Is.Empty);
            Assert.That(target.elements, Is.EqualTo(new[] { "Game.Tool" }));
            layout.Move("Game.Tool", null);
            Assert.That(layout.Placed, Is.Empty);
            Assert.That(layout.bindings.Single().label, Is.EqualTo("Remembered tool"));
            Assert.That(layout.Validate(), Is.Empty);
        }

        [Test] public void FixedGameCannotBeRemovedAsAnAuthoringContainer() {
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>();
            try {
                var before = EditorJsonUtility.ToJson(settings);
                Assert.Throws<ArgumentException>(() => DebugSettingsProvider.RemoveLayout(settings, "game"));
                Assert.That(EditorJsonUtility.ToJson(settings), Is.EqualTo(before));
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }

        [TestCase("group")] [TestCase("row")]
        public void RemovingOccupiedContainerConfirmsItsContentsAndSupportsOneUndo(string kind) {
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>();
            var row = new DebugRow { elements = new() { "Review.Orphan" } };
            var group = new DebugGroup { label = "Review group", rows = new() { row } };
            settings.tools.layout.groups.Add(group);
            settings.tools.layout.Remember("Review.Orphan", "Remembered label", "Review source", "Review");
            object container = kind is "group" ? group : row;
            var original = EditorJsonUtility.ToJson(settings); var confirmations = 0;
            try {
                Assert.That(DebugSettingsProvider.RemoveLayout(settings, container, (title, message) => {
                    ++confirmations;
                    Assert.That(title, Does.Contain(kind));
                    Assert.That(message, Does.Contain("1 element(s)").And.Contain("Remembered label").And.Contain("Review source").And.Contain("Review.Orphan"));
                    if (kind is "group") Assert.That(message, Does.Contain("Review group").And.Contain(row.id));
                    return false;
                }), Is.False);
                Assert.That(EditorJsonUtility.ToJson(settings), Is.EqualTo(original));
                Undo.IncrementCurrentGroup();
                Assert.That(DebugSettingsProvider.RemoveLayout(settings, container, (_, _) => { ++confirmations; return true; }), Is.True);
                Undo.FlushUndoRecordObjects();
                Assert.That(settings.tools.layout.Placed, Is.Empty); Assert.That(confirmations, Is.EqualTo(2));
                Undo.PerformUndo(); Assert.That(EditorJsonUtility.ToJson(settings), Is.EqualTo(original));
            } finally { Undo.ClearUndo(settings); UnityEngine.Object.DestroyImmediate(settings); }
        }

        [TestCase("group")] [TestCase("row")] public void EmptyContainerRemovesWithoutConfirmation(string kind) {
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>(); var group = new DebugGroup(); var row = new DebugRow();
            settings.tools.layout.groups.Add(group); if (kind == "row") group.rows.Add(row);
            try {
                Assert.That(DebugSettingsProvider.RemoveLayout(settings, kind == "group" ? (object)group : row, (_, _) => throw new Exception("Empty container should not prompt")), Is.True);
                if (kind == "group") Assert.That(settings.tools.layout.groups, Is.Empty);
                else Assert.That(group.rows, Is.Empty);
            } finally { Undo.ClearUndo(settings); UnityEngine.Object.DestroyImmediate(settings); }
        }

        [Test] public void CancelAndDismissDoNotResolveEitherMutation() {
            var calls = 0;
            DebugSettingsActions.Resolve(0, () => ++calls, () => ++calls);
            DebugSettingsActions.Resolve(-1, () => ++calls, () => ++calls);
            Assert.That(calls, Is.Zero);
        }

        [Test] public void DeferredChoiceKeepsItsOwnerAfterPageDeactivationAndRunsOnce() {
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>();
            try {
                var calls = 0;
                var accepted = DebugSettingsActions.Guard(settings, () => ++calls, () => settings);
                // No page/tree/window is required to retain this reviewed mutation.
                accepted(); accepted();
                Assert.That(calls, Is.EqualTo(1));
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }

        [Test] public void ReopeningSameOwnerKeepsCanceledEditsAsTheNewDiscardBaseline() {
            Assume.That(File.Exists(DebugCompiler.Snapshot), Is.False, "Run this case in a fresh disposable fixture before Apply creates its snapshot; never move or delete an existing snapshot.");
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>();
            settings.flags.Add(new DebugFlag { id = 1, key = "A" });
            try {
                var firstVisit = DebugSettingsProvider.BeginVisit(settings);
                settings.flags[0].key = "B";
                var canceledDiscard = DebugSettingsActions.Guard(settings, () => DebugCompiler.Discard(settings, firstVisit), () => settings);
                DebugSettingsActions.Resolve(0, canceledDiscard);
                Assert.That(settings.flags[0].key, Is.EqualTo("B"), "Cancel must retain this visit's edits.");
                var retained = EditorJsonUtility.ToJson(settings);
                var secondVisit = DebugSettingsProvider.BeginVisit(settings);
                Assert.That(DebugCompiler.Changed(settings, secondVisit), Is.False, "An untouched reopened visit must not inherit the prior visit's change detection.");
                settings.flags[0].key = "C";
                Assert.That(DebugCompiler.Changed(settings, secondVisit), Is.True);
                var pendingDiscard = DebugSettingsActions.Guard(settings, () => DebugCompiler.Discard(settings, secondVisit), () => settings);
                DebugSettingsProvider.BeginVisit(settings);
                DebugSettingsActions.Resolve(1, pendingDiscard);
                Assert.That(EditorJsonUtility.ToJson(settings), Is.EqualTo(retained), "The already queued Discard must retain its captured B baseline even after another activation.");
                Assert.That(DebugCompiler.Changed(settings, secondVisit), Is.False);
                Assert.That(File.Exists(DebugCompiler.Snapshot), Is.False, "Discard fallback must not create an applied snapshot.");
            } finally {
                DebugSettingsProvider.BeginVisit(null);
                Undo.ClearUndo(settings); UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [TestCase("replaced")] [TestCase("destroyed")] [TestCase("edited")]
        public void DeferredChoiceRejectsChangedOrMissingOwner(string change) {
            var owner = ScriptableObject.CreateInstance<DebugProjectSettings>();
            var replacement = ScriptableObject.CreateInstance<DebugProjectSettings>();
            var current = owner; var calls = 0;
            try {
                var accepted = DebugSettingsActions.Guard(owner, () => ++calls, () => current);
                if (change == "replaced") current = replacement;
                else if (change == "destroyed") UnityEngine.Object.DestroyImmediate(owner);
                else owner.flags.Add(new DebugFlag());
                Assert.Throws<InvalidOperationException>(() => accepted());
                Assert.That(calls, Is.Zero);
            } finally { if (owner != null) UnityEngine.Object.DestroyImmediate(owner); UnityEngine.Object.DestroyImmediate(replacement); }
        }

        [Test] public void IssueActionsReachTheInvalidFieldWithoutRepairingImportedState() {
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>();
            try {
                settings.flags.Add(new DebugFlag { id = 1, key = "bad key" });
                settings.tools.logTextBytes = 16;
                settings.tools.gestureInterval = float.NaN;
                var original = EditorJsonUtility.ToJson(settings);
                using var serialized = new SerializedObject(settings);
                var issues = DebugCompiler.Issues(settings);
                Assert.That(DebugSettingsProvider.IssuePath(settings, issues.Single(i => i.StartsWith("Invalid C#"))), Is.EqualTo("flags.Array.data[0].key"));
                Assert.That(DebugSettingsProvider.IssuePath(settings, issues.Single(i => i.StartsWith("Log entries"))), Is.EqualTo("tools.logTextBytes"));
                Assert.That(DebugSettingsProvider.IssuePath(settings, issues.Single(i => i.StartsWith("Recovery gesture"))), Is.EqualTo("tools.gestureInterval"));
                foreach (var issue in issues) {
                    var path = DebugSettingsProvider.IssuePath(settings, issue);
                    if (path != null) Assert.That(serialized.FindProperty(path), Is.Not.Null, issue);
                }
                Assert.That(EditorJsonUtility.ToJson(settings), Is.EqualTo(original));
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }


    }
}