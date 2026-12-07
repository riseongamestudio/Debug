using System.IO;
using NUnit.Framework;
using RiseOn.Debug.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Tests {
    public class DebugUIEditorTests {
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