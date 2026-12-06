using System;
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
            var layout = new DebugLayout { tabs = new() { new DebugTab { groups = new() { new DebugGroup { rows = new() { row } } } } } };
            layout.Move(source, row, row.elements.IndexOf(before));
            Assert.That(row.elements, Is.EqualTo(expected.Split(','))); Assert.That(layout.Validate(), Is.Empty);
        }

        [Test] public void DropAcrossRowsAndAtEndKeepsOnePlacement() {
            var source = new DebugRow { elements = new() { "A", "B" } }; var target = new DebugRow { elements = new() { "C", "D" } };
            var layout = new DebugLayout { tabs = new() { new DebugTab { groups = new() { new DebugGroup { rows = new() { source, target } } } } } };
            layout.Move("A", target, target.elements.IndexOf("D"));
            Assert.That(target.elements, Is.EqualTo(new[] { "C", "A", "D" }));
            layout.Move("C", target); Assert.That(target.elements, Is.EqualTo(new[] { "A", "D", "C" }));
            Assert.That(source.elements, Is.EqualTo(new[] { "B" })); Assert.That(layout.Validate(), Is.Empty);
        }

        [TestCase("tab")] [TestCase("group")] [TestCase("row")]
        public void RemovingOccupiedContainerConfirmsItsContentsAndSupportsOneUndo(string kind) {
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>();
            var row = new DebugRow { elements = new() { "Review.Orphan" } };
            var group = new DebugGroup { label = "Review group", rows = new() { row } };
            var tab = new DebugTab { label = "Review tab", groups = new() { group } };
            settings.tools.layout.tabs.Add(tab);
            settings.tools.layout.Remember("Review.Orphan", "Remembered label", "Review source", "Review");
            object container = kind is "tab" ? tab : kind is "group" ? group : row;
            var original = EditorJsonUtility.ToJson(settings); var confirmations = 0;
            try {
                Assert.That(DebugSettingsProvider.RemoveLayout(settings, container, (title, message) => {
                    ++confirmations;
                    Assert.That(title, Does.Contain(kind));
                    Assert.That(message, Does.Contain("1 element(s)").And.Contain("Remembered label").And.Contain("Review source").And.Contain("Review.Orphan"));
                    if (kind is "tab") Assert.That(message, Does.Contain("Review group").And.Contain(row.id));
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

        [Test] public void EmptyContainerRemovesWithoutConfirmation() {
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>(); var tab = new DebugTab(); settings.tools.layout.tabs.Add(tab);
            try {
                Assert.That(DebugSettingsProvider.RemoveLayout(settings, tab, (_, _) => throw new Exception("Empty tab should not prompt")), Is.True);
                Assert.That(settings.tools.layout.tabs, Is.Empty);
            } finally { Undo.ClearUndo(settings); UnityEngine.Object.DestroyImmediate(settings); }
        }


    }
}