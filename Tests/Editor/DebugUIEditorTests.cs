using System.IO;
using NUnit.Framework;
using RiseOn.Debug.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Tests {
    public class DebugUIEditorTests {
        [TestCase(0, 210)]
        [TestCase(1, 210)]
        [TestCase(0, 390)]
        [TestCase(1, 390)]
        public void NamedStructureRowEditsInPlaceAndKeepsItsGrip(int depth, int width) {
            var host = ScriptableObject.CreateInstance<TitleHost>();
            try {
                host.position = new Rect(90, 90, width, 120);
                host.ShowUtility();
                var selected = 0;
                var changes = 0;
                var label = "Alpha";
                var item = DebugSettingsProvider.CreateNameRow(label, "identity", depth, () => selected++,
                    (value, _) => { changes++; label = value; }, out var grip, out var field);
                host.rootVisualElement.Add(item);
                var paint = typeof(EditorWindow).GetMethod("RepaintImmediately", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                Assert.That(paint, Is.Not.Null);
                for (var i = 0; i < 4; i++) paint.Invoke(host, null);
                Assert.That(field.isDelayed, Is.True);
                Assert.That(field.label, Is.Null.Or.Empty);
                Assert.That(field.value, Is.EqualTo("Alpha"));
                Assert.That(field.worldBound.width, Is.GreaterThan(100));
                Assert.That(field.worldBound.xMin, Is.GreaterThanOrEqualTo(grip.worldBound.xMax));
                Assert.That(field.worldBound.xMax, Is.LessThanOrEqualTo(item.worldBound.xMax + 1));
                Assert.That(field.worldBound.height, Is.LessThanOrEqualTo(item.worldBound.height + 1));
                Assert.That(grip.worldBound.width, Is.GreaterThan(15));
                field.Focus();
                paint.Invoke(host, null);
                Assert.That(selected, Is.Positive);
                Assert.That(changes, Is.Zero);
                field.value = "Beta";
                Assert.That(changes, Is.EqualTo(1));
                Assert.That(label, Is.EqualTo("Beta"));
                Assert.That(item.name, Is.EqualTo("author:identity"));
                Assert.That(field.name, Is.EqualTo("name:identity"));
                Assert.That(item.Q<TextField>(), Is.SameAs(field));
                Assert.That(item.Q<Button>(), Is.SameAs(grip));
            } finally { if (host) host.Close(); }
        }

        private sealed class TitleHost : EditorWindow { }

        [Test] public void ThemeReadsEditorSkin() {
            Assert.That(DebugTheme.IsDark, Is.EqualTo(EditorGUIUtility.isProSkin));
        }
        [TestCase(20000)] [TestCase(24999)] [TestCase(29999)]
        public void SortingOrderRemainsEditableWithinDevRange(int order) {
            Assert.That(new DebugToolsConfig { sortingOrder = order }.Validate(), Is.Empty);
            Assert.That(new DebugToolsConfig().sortingOrder, Is.EqualTo(25000));
        }
        [Test] public void ApplyPreservesExistingPanelAndStylesheet() {
            const string customPath = "Assets/DebugUIStyleTest.uss";
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>();
            var applied = File.ReadAllBytes(DebugCompiler.SharedInput);
            var snapshot = File.Exists(DebugCompiler.Snapshot) ? File.ReadAllBytes(DebugCompiler.Snapshot) : null;
            try {
                File.WriteAllText(customPath, ".debug-menu { border-radius: 17px; }");
                AssetDatabase.ImportAsset(customPath);
                var style = AssetDatabase.LoadAssetAtPath<StyleSheet>(customPath);
                var panel = DebugProjectSettings.Find().tools.panel;
                settings.tools.style = style; settings.tools.panel = panel;
                DebugCompiler.Apply(settings);
                Assert.That(settings.tools.style, Is.SameAs(style));
                Assert.That(settings.tools.panel, Is.SameAs(panel));
                DebugCompiler.Apply(settings);
                Assert.That(settings.tools.style, Is.SameAs(style));
            } finally {
                File.WriteAllBytes(DebugCompiler.SharedInput, applied);
                if (snapshot != null) File.WriteAllBytes(DebugCompiler.Snapshot, snapshot); else File.Delete(DebugCompiler.Snapshot);
                AssetDatabase.ImportAsset(DebugCompiler.SharedInput);
                AssetDatabase.DeleteAsset(customPath);
                Object.DestroyImmediate(settings);
            }
        }
    }
}