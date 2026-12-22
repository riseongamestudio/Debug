using System;
using System.IO;
using System.Linq;
using RiseOn.Debug.Editor;
using UnityEditor;
using UnityEngine;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Tests {
    internal sealed class DebugConventionTests {
        [Test] public void FailedApplyDoesNotMarkAnOlderConfigurationAsCurrent() {
            var settings = UnityEngine.Object.Instantiate(DebugProjectSettings.Find());
            var input = File.ReadAllBytes(DebugCompiler.SharedInput);
            try {
                settings.tools.layout.appliedVersion = 0;
                settings.flags.Add(new DebugFlag { id = settings.nextId++, key = "invalid key" });
                Assert.Throws<InvalidOperationException>(() => DebugCompiler.Apply(settings));
                Assert.That(settings.tools.layout.appliedVersion, Is.Zero);
                Assert.That(DebugCompiler.UnappliedReason(settings), Is.EqualTo(DebugApply.OlderSettings));
                Assert.That(File.ReadAllBytes(DebugCompiler.SharedInput), Is.EqualTo(input));
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
        [Test] public void OlderAppliedSettingsHaveOneReasonForSettingsAndPlayOrBuild() {
            var settings = UnityEngine.Object.Instantiate(DebugProjectSettings.Find());
            var input = File.ReadAllBytes(DebugCompiler.SharedInput);
            try {
                settings.tools.layout.appliedVersion = 0;
                Assert.That(DebugCompiler.IsApplied(settings), Is.False);
                Assert.That(DebugCompiler.UnappliedReason(settings), Is.EqualTo(DebugApply.OlderSettings));
                Assert.That(DebugCompiler.UnappliedReason(settings), Does.Contain("older version").And.Contain(DebugApply.Label));
                settings.tools.layout.appliedVersion = DebugApply.Version;
                settings.tools.sortingOrder++;
                Assert.That(DebugCompiler.IsApplied(settings), Is.False);
                Assert.That(DebugCompiler.UnappliedReason(settings), Does.Not.Contain("older version"));
                Assert.That(File.ReadAllBytes(DebugCompiler.SharedInput), Is.EqualTo(input));
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
        [Test] public void PlayerLayoutReportsOldContractAndMissingCurrentCategorySeparately() {
            var player = new DebugElementInfo("Old:Reset", "Reset progress", "Old", "Action", _ => new Button(), null, null, null);
            var old = JsonUtility.FromJson<DebugLayout>("{\"groups\":[],\"bindings\":[]}");
            Assert.That(old.appliedVersion, Is.Zero);
            Assert.That(Assert.Throws<InvalidOperationException>(() => old.Category(player)).Message, Does.Contain(DebugApply.OlderSettings));
            old.appliedVersion = DebugApply.Version;
            var message = Assert.Throws<InvalidOperationException>(() => old.Category(player)).Message;
            Assert.That(message, Does.Not.Contain("older version").And.Contain(DebugApply.Label));
            old.Remember(player.Key, player.Label, player.Source, "Friendly Pack");
            var restored = JsonUtility.FromJson<DebugLayout>(JsonUtility.ToJson(old));
            Assert.That(restored.appliedVersion, Is.EqualTo(DebugApply.Version));
            Assert.That(restored.Category(player), Is.EqualTo("Friendly Pack"));
        }
        [Test] public void DiscardAppliedAuthoringPreservesCompilerInput() {
            var source = DebugProjectSettings.Find();
            var settings = UnityEngine.Object.Instantiate(source); settings.name = source.name;
            var input = File.ReadAllBytes(DebugCompiler.SharedInput);
            var original = File.Exists(DebugCompiler.Snapshot) ? File.ReadAllBytes(DebugCompiler.Snapshot) : null;
            try {
                DebugCompiler.WriteSnapshot(source);
                settings.tools.sortingOrder++;
                Assert.That(DebugCompiler.IsApplied(settings), Is.False);
                DebugCompiler.Discard(settings, null);
                Assert.That(DebugCompiler.IsApplied(settings), Is.True);
                Assert.That(File.ReadAllBytes(DebugCompiler.SharedInput), Is.EqualTo(input));
            } finally {
                UnityEngine.Object.DestroyImmediate(settings);
                if (original != null) File.WriteAllBytes(DebugCompiler.Snapshot, original); else File.Delete(DebugCompiler.Snapshot);
            }
        }
        [Test] public void DiscardBeforeFirstApplyRestoresEntryAuthoring() {
            var original = File.Exists(DebugCompiler.Snapshot) ? File.ReadAllBytes(DebugCompiler.Snapshot) : null;
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>();
            try {
                if (File.Exists(DebugCompiler.Snapshot)) File.Delete(DebugCompiler.Snapshot);
                var baseline = EditorJsonUtility.ToJson(settings);
                settings.flags.Add(new DebugFlag { key = "Pending" });
                DebugCompiler.Discard(settings, baseline);
                Assert.That(settings.flags, Is.Empty);
            } finally {
                UnityEngine.Object.DestroyImmediate(settings);
                if (original != null) { Directory.CreateDirectory("UserSettings"); File.WriteAllBytes(DebugCompiler.Snapshot, original); }
            }
        }
        [Test] public void PendingAuthoringOnlyPromptsForChangesMadeDuringThisVisit() {
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>();
            try {
                var baseline = EditorJsonUtility.ToJson(settings);
                Assert.That(DebugCompiler.Changed(settings, baseline), Is.False);
                settings.tools.sortingOrder++;
                Assert.That(DebugCompiler.Changed(settings, baseline), Is.True);
                settings.tools.sortingOrder--;
                Assert.That(DebugCompiler.Changed(settings, baseline), Is.False);
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
        [Test] public void AutomaticCategoryUsesTheOfficialAssemblyOwner() {
            const string key = "Convention.Owner";
            var entries = (System.Collections.IDictionary)typeof(DebugCatalog).GetField("entries", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            var previous = entries.Contains(key) ? entries[key] : null;
            try {
                var owner = typeof(DebugConventionTests).Assembly;
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(owner);
                Assert.That(package, Is.Not.Null);
                var expected = package.displayName.StartsWith("RiseOn ", StringComparison.Ordinal) ? package.displayName.Substring(7) : package.displayName;
                DebugCatalog.RegisterGenerated(key, "Reset progress", owner.GetName().Name, "Action", _ => new Button(), null, null, null);
                Assert.That(DebugCatalog.Elements.Single(e => e.Key is key).Category, Is.EqualTo(expected));
            } finally { if (previous == null) entries.Remove(key); else entries[key] = previous; }
        }
        [Test] public void AppliedCategoriesRoundTripForUnplacedPlayerDeclarations() {
            var config = new DebugToolsConfig();
            config.layout.Remember("Package:Reset", "Reset progress", "Package", "Friendly Pack");
            var restored = JsonUtility.FromJson<DebugToolsConfig>(JsonUtility.ToJson(config));
            var player = new DebugElementInfo("Package:Reset", "Reset progress", "Package", "Action", _ => new Button(), null, null, null);
            Assert.That(restored.layout.Placed, Is.Empty);
            Assert.That(restored.layout.Category(player), Is.EqualTo("Friendly Pack"));
            var explicitCategory = new DebugElementInfo(player.Key, player.Label, player.Source, player.Kind, player.Create, null, null, "Custom");
            Assert.That(restored.layout.Category(explicitCategory), Is.EqualTo("Custom"));
            var missing = Assert.Throws<InvalidOperationException>(() => new DebugLayout().Category(player));
            Assert.That(missing.Message, Does.Contain("Apply flags and tools"));
        }
        [Test] public void OthersGroupsFriendlyCategoryAndKeepsCaptionAndSourceSeparate() {
            const string key = "Convention.Category";
            var entries = (System.Collections.IDictionary)typeof(DebugCatalog).GetField("entries", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            var previous = entries.Contains(key) ? entries[key] : null;
            try {
                DebugCatalog.RegisterGenerated(key, "Reset progress", "Technical.Assembly", "Action", _ => new Button { text = "Reset progress" }, null, null, "Friendly Pack");
                var menu = DebugMenu.Render(new DebugLayout(), true);
                var group = menu.Query<Foldout>().ToList().Single(f => f.text is "Friendly Pack");
                Assert.That(group.Q(key).Q<Button>().text, Is.EqualTo("Reset progress"));
                Assert.That(group.Q(key).tooltip, Does.Contain("Technical.Assembly"));
                Assert.That(menu.Query<Foldout>().ToList().Any(f => f.text is "Technical.Assembly"), Is.False);
            } finally { if (previous == null) entries.Remove(key); else entries[key] = previous; }
        }
    }
}