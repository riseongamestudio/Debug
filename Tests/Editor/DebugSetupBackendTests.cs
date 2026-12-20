using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiseOn.Debug.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Tests {
    [Category("UnityRequired")]
    public sealed class DebugSetupBackendTests {
        DebugProjectSettings owner;
        string authoring;
        bool existed, dirty;
        readonly Dictionary<string, byte[]> files = new();
        readonly List<string> absentFolders = new();

        [SetUp] public void SetUp() {
            owner = DebugProjectSettings.Find(); existed = owner != null;
            if (existed) { authoring = EditorJsonUtility.ToJson(owner); dirty = EditorUtility.IsDirty(owner); }
            foreach (var output in new[] { DebugProjectSettings.Path, DebugCompiler.SharedInput }) {
                var path = output;
                Remember(path);
                while (path.StartsWith("Assets/", StringComparison.Ordinal)) {
                    Remember(path + ".meta");
                    path = Path.GetDirectoryName(path).Replace('\\', '/');
                    if (!Directory.Exists(path) && !absentFolders.Contains(path)) absentFolders.Add(path);
                }
            }
            owner = DebugProjectSettings.Create();
            var defaults = ScriptableObject.CreateInstance<DebugProjectSettings>();
            try { var name = owner.name; EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(defaults), owner); owner.name = name; }
            finally { UnityEngine.Object.DestroyImmediate(defaults); }
            owner.tools.panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(DebugCompiler.PanelPath);
            owner.tools.style = AssetDatabase.LoadAssetAtPath<StyleSheet>("Packages/com.riseon.debug/Runtime/Tools/Assets/Debug.uss");
            Directory.CreateDirectory(Path.GetDirectoryName(DebugCompiler.SharedInput));
            File.WriteAllText(DebugCompiler.SharedInput, "V|1\n");
        }
        void Remember(string path) { if (!files.ContainsKey(path)) files[path] = File.Exists(path) ? File.ReadAllBytes(path) : null; }
        [TearDown] public void TearDown() {
            if (!existed && owner != null) AssetDatabase.DeleteAsset(DebugProjectSettings.Path);
            if (existed && owner != null) { EditorJsonUtility.FromJsonOverwrite(authoring, owner); if (!dirty) EditorUtility.ClearDirty(owner); }
            foreach (var pair in files) {
                if (pair.Value == null) { if (File.Exists(pair.Key)) File.Delete(pair.Key); }
                else { Directory.CreateDirectory(Path.GetDirectoryName(pair.Key)); File.WriteAllBytes(pair.Key, pair.Value); }
            }
            foreach (var folder in absentFolders.OrderByDescending(path => path.Length))
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
            files.Clear(); absentFolders.Clear(); AssetDatabase.Refresh();
        }

        [Test] public void ProductionPreviewRetainsAuthoringAndListsCompilerAndLocalArtifacts() {
            var authored = EditorJsonUtility.ToJson(owner);
            var input = File.ReadAllBytes(DebugCompiler.SharedInput);
            var backend = new DebugSetupBackend(); var state = backend.State;
            var changes = backend.Preview(DebugSetupAction.ApplyCatalog);
            foreach (var path in new[] { AssetDatabase.GetAssetPath(owner), DebugCompiler.SharedInput, DebugCompiler.LocalInput, DebugCompiler.Snapshot, DebugSetupBackend.LocalIgnore })
                Assert.That(changes.Any(change => change.path == path), Is.True, path);
            Assert.That(changes.Any(change => change.path == DebugCompiler.PanelPath), Is.EqualTo(owner.tools.panel == null));
            Assert.That(changes.Any(change => change.path == DebugCompiler.ThemePath), Is.EqualTo(!File.Exists(DebugCompiler.ThemePath)));
            Assert.AreEqual(authored, EditorJsonUtility.ToJson(owner));
            CollectionAssert.AreEqual(input, File.ReadAllBytes(DebugCompiler.SharedInput)); Assert.AreEqual(state, backend.State);
            Assert.That(changes.Any(change => change.path == DebugCompiler.SharedInput + ".meta"), Is.EqualTo(!File.Exists(DebugCompiler.SharedInput + ".meta")));
        }
        [Test] public void ProductionCreationPreservesExistingOwnerAndIsNoOp() {
            var backend = new DebugSetupBackend(); var json = EditorJsonUtility.ToJson(owner);
            Assert.IsEmpty(backend.Preview(DebugSetupAction.Create));
            Assert.AreSame(owner, DebugProjectSettings.Create()); Assert.AreEqual(json, EditorJsonUtility.ToJson(owner));
        }
        [Test] public void UnsavedSettingAndSameTimestampLocalOutputEditsChangePreparationState() {
            var backend = new DebugSetupBackend(); var before = backend.State;
            owner.tools.sortingOrder++; Assert.AreNotEqual(before, backend.State); owner.tools.sortingOrder--;
            var time = File.GetLastWriteTimeUtc(DebugCompiler.SharedInput);
            File.WriteAllText(DebugCompiler.SharedInput, "V|2\n"); File.SetLastWriteTimeUtc(DebugCompiler.SharedInput, time);
            Assert.AreNotEqual(before, backend.State);
        }
        [Test] public void NewFlagIdsAreAllocatedOnlyOnTemporaryPreparation() {
            owner.flags.Add(new DebugFlag { id = 0, key = "HeadlessNewFlag" });
            var json = EditorJsonUtility.ToJson(owner);
            new DebugSetupBackend().Preview(DebugSetupAction.ApplyCatalog);
            Assert.AreEqual(json, EditorJsonUtility.ToJson(owner)); Assert.AreEqual(0, owner.flags[0].id);
        }
        [TestCase("OldName", 1)] [TestCase("HeadlessFlag", 2)]
        public void FlagRenamesAndRemovalsAreRefusedBeforeInteractiveCallerAnalysis(string name, int previousId) {
            owner.flags.Add(new DebugFlag { id = 1, key = "HeadlessFlag" });
            File.WriteAllText(DebugCompiler.SharedInput, "F|" + previousId + "|" + name + "|0|1|0|type\n");
            var before = EditorJsonUtility.ToJson(owner);
            var error = Assert.Throws<InvalidOperationException>(() => new DebugSetupBackend().Preview(DebugSetupAction.ApplyCatalog));
            StringAssert.Contains("production refactor workflow", error.Message);
            Assert.AreEqual(before, EditorJsonUtility.ToJson(owner));
        }
        [Test] public void DuplicateSettingsAreRejectedWithoutCreatingOutputs() {
            var folder = "Assets/DebugSetupDuplicate-" + Guid.NewGuid().ToString("N");
            var duplicate = ScriptableObject.CreateInstance<DebugProjectSettings>();
            try {
                Directory.CreateDirectory(folder); AssetDatabase.Refresh(); AssetDatabase.CreateAsset(duplicate, folder + "/Duplicate.asset");
                Assert.Throws<InvalidOperationException>(() => new DebugSetupBackend().Preview(DebugSetupAction.Create));
                Assert.Throws<InvalidOperationException>(() => new DebugSetupBackend().Preview(DebugSetupAction.ApplyCatalog));
            } finally { AssetDatabase.DeleteAsset(folder); if (duplicate != null) UnityEngine.Object.DestroyImmediate(duplicate); }
        }
    }
}