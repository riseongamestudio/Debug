using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RiseOn.Debug.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Tests {
    // File mutations require an isolated applied test project, never a game.
    public sealed class DebugPageCacheRegressionTests {
        [TestCase(false)] [TestCase(true)]
        public void DirtyPanelAndStyleRefreshTransientAndSavedAuthoring(bool saved) {
            var folder = "Assets/DebugCacheRegression-" + Guid.NewGuid().ToString("N");
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>();
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            var style = ScriptableObject.CreateInstance<StyleSheet>();
            settings.tools.panel = panel; settings.tools.style = style;
            try {
                if (saved) {
                    AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
                    AssetDatabase.CreateAsset(panel, folder + "/Panel.asset");
                    AssetDatabase.CreateAsset(style, folder + "/Style.asset");
                    AssetDatabase.CreateAsset(settings, folder + "/Settings.asset");
                    AssetDatabase.SaveAssets();
                }
                var dependencies = EditorUtility.CollectDependencies(new UnityEngine.Object[] { settings });
                TestContext.WriteLine("saved=" + saved + " panelCollected=" + dependencies.Contains(panel) + " styleCollected=" + dependencies.Contains(style));
                if (saved) Assert.That(dependencies.Contains(panel), Is.True, "saved native dependency witness");
                using var cache = new DebugPageCache();
                var first = cache.Read(settings); var dirty = EditorUtility.GetDirtyCount(panel);
                panel.sortingOrder++; EditorUtility.SetDirty(panel);
                Assert.That(EditorUtility.GetDirtyCount(panel), Is.Not.EqualTo(dirty));
                var second = cache.Read(settings);
                Assert.That(second, Is.Not.SameAs(first));
                dirty = EditorUtility.GetDirtyCount(style); EditorUtility.SetDirty(style);
                Assert.That(EditorUtility.GetDirtyCount(style), Is.Not.EqualTo(dirty));
                Assert.That(cache.Read(settings), Is.Not.SameAs(second));
            } finally {
                if (saved) AssetDatabase.DeleteAsset(folder);
                if (settings) UnityEngine.Object.DestroyImmediate(settings);
                if (panel) UnityEngine.Object.DestroyImmediate(panel);
                if (style) UnityEngine.Object.DestroyImmediate(style);
            }
        }

        [Test]
        public void SameMetadataExternalRewriteRefreshesOnExistingUpdateHandler() {
            Assert.That(File.Exists(DebugCompiler.SharedInput), Is.True, "requires isolated applied fixture");
            var input = File.ReadAllBytes(DebugCompiler.SharedInput);
            var stamp = File.GetLastWriteTimeUtc(DebugCompiler.SharedInput);
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>();
            settings.flags.Add(new DebugFlag { id = 1, key = "Now" });
            try {
                File.WriteAllText(DebugCompiler.SharedInput, "F|1|Old|0|1|0|expr\n");
                using var cache = new DebugPageCache();
                var first = cache.Read(settings);
                var beforeStamp = File.GetLastWriteTimeUtc(DebugCompiler.SharedInput);
                var beforeSize = new FileInfo(DebugCompiler.SharedInput).Length;
                File.WriteAllText(DebugCompiler.SharedInput, "F|1|Bad|0|1|0|expr\n");
                File.SetLastWriteTimeUtc(DebugCompiler.SharedInput, beforeStamp);
                Assert.That(new FileInfo(DebugCompiler.SharedInput).Length, Is.EqualTo(beforeSize));
                Assert.That(File.GetLastWriteTimeUtc(DebugCompiler.SharedInput), Is.EqualTo(beforeStamp));
                Assert.That(cache.Read(settings), Is.SameAs(first), "Read/scroll stays in memory before the bounded update");
                typeof(DebugPageCache).GetField("nextInputCheck", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(cache, double.NegativeInfinity);
                typeof(DebugPageCache).GetMethod("PollInput", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(cache, null);
                var next = cache.Read(settings);
                Assert.That(next, Is.Not.SameAs(first));
                Assert.That(next.Renames.Single().From, Is.EqualTo("Bad"));
                Assert.That(next.Applied, Is.EqualTo(DebugCompiler.IsApplied(settings)));
            } finally {
                File.WriteAllBytes(DebugCompiler.SharedInput, input);
                File.SetLastWriteTimeUtc(DebugCompiler.SharedInput, stamp);
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }
    }
}