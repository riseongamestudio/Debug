using System;
using System.Collections;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RiseOn.Debug.Tests {
    public sealed class DebugMenuLayoutWarmupPlayTests {
        [UnityTest] public IEnumerator PrewarmMeasuresHiddenDisabledMenuThenStopsAllWarmupWork() {
            RequireTester();
            using var preferences = new SavedPreferences();
            using var scope = new FreshHost();
            var clock = Stopwatch.StartNew();
            int firstFrame = Time.frameCount;
            scope.host.PrewarmMenu();
            var menu = scope.root.Q("debug-menu");
            bool measured = false;
            menu.RegisterCallback<GeometryChangedEvent>(e => measured |= e.newRect.width > 0 && e.newRect.height > 0);
            Assert.That(scope.host.MenuLayoutWarmupPending, Is.True);
            Assert.That(menu.style.visibility.value, Is.EqualTo(Visibility.Hidden));
            Assert.That(menu.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(menu.style.opacity.value, Is.Zero);
            for (var frame = 0; frame < 10 && scope.host.MenuLayoutWarmupPending; ++frame) {
                Assert.That(menu.enabledInHierarchy, Is.False, "Warmup must never enable hidden controls.");
                Assert.That(menu.pickingMode, Is.EqualTo(PickingMode.Ignore));
                Assert.That(scope.host.IsOpen, Is.False);
                yield return null;
            }
            Assert.That(measured, Is.True, "A constructed display:none tree is not a layout prewarm.");
            Assert.That(scope.host.MenuLayoutWarmupPending, Is.False, "Warmup has a finite frame budget.");
            Assert.That(menu.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(menu.style.visibility.keyword, Is.EqualTo(StyleKeyword.Null));
            Assert.That(menu.enabledInHierarchy, Is.False);
            TestContext.WriteLine($"DEBUG_LAYOUT_WARMUP ms={clock.Elapsed.TotalMilliseconds:F3} frames={Time.frameCount - firstFrame} measured={measured}");
            for (var frame = 0; frame < 3; ++frame) yield return null;
            Assert.That(scope.host.MenuLayoutWarmupPending, Is.False);
            Assert.That(scope.root.Q("debug-menu"), Is.SameAs(menu));
            Assert.That(menu.style.display.value, Is.EqualTo(DisplayStyle.None), "Idle menu must not keep a layout-visible tree.");
        }

        [UnityTest] public IEnumerator UserOpenDuringWarmupIsImmediateAndCannotBeHiddenByLateCompletion() {
            RequireTester();
            using var preferences = new SavedPreferences();
            using var scope = new FreshHost();
            scope.host.PrewarmMenu();
            var menu = scope.root.Q("debug-menu");
            Assert.That(scope.host.MenuLayoutWarmupPending, Is.True);
            scope.host.ShowMenu(true);
            Assert.That(scope.host.MenuLayoutWarmupPending, Is.False);
            Assert.That(scope.host.IsOpen, Is.True);
            Assert.That(menu.enabledInHierarchy, Is.True);
            Assert.That(menu.style.visibility.keyword, Is.EqualTo(StyleKeyword.Null));
            // Go past the entire warmup budget. A stale completion must not close it.
            for (var frame = 0; frame < 12; ++frame) yield return null;
            Assert.That(menu.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(menu.resolvedStyle.visibility, Is.EqualTo(Visibility.Visible));
            Assert.That(scope.host.IsOpen, Is.True);
            Assert.That(scope.root.Q("debug-menu"), Is.SameAs(menu));
        }

        [UnityTest] public IEnumerator HiddenLayoutPrewarmsIconsWithoutOpeningAndDisposesOwnedGeometry() {
            RequireTester();
            using var preferences = new SavedPreferences();
            using var scope = new FreshHost();
            scope.host.PrewarmMenu();
            var menu = scope.root.Q("debug-menu");
            var icons = menu.Query<DebugIcon>().ToList();
            Assert.That(icons.Count, Is.GreaterThan(0));
            for (var frame = 0; frame < 10 && scope.host.MenuLayoutWarmupPending; ++frame) yield return null;
            Assert.That(scope.host.MenuLayoutWarmupPending, Is.False);
            Assert.That(scope.host.IsOpen, Is.False);
            Assert.That(menu.enabledInHierarchy, Is.False);
            Assert.That(menu.style.display.value, Is.EqualTo(DisplayStyle.None));
            foreach (var icon in icons) {
                Assert.That(icon.GeometryReady, Is.True, "Hidden layout must prepare retained icon paths.");
                var builds = icon.GeometryBuildCount;
                icon.PrewarmGeometry(); icon.PrewarmGeometry();
                Assert.That(icon.GeometryBuildCount, Is.EqualTo(builds), "Stable shape/color must reuse geometry.");
            }
            // Use a separate attached icon so removing it cannot disturb real commands.
            var owned = new DebugIcon(DebugIcon.Mark.Info);
            owned.style.visibility = Visibility.Hidden;
            owned.style.width = owned.style.height = 24;
            owned.style.color = Color.cyan;
            scope.root.Add(owned);
            yield return null; yield return null;
            owned.PrewarmGeometry();
            Assert.That(owned.GeometryReady, Is.True);
            var count = owned.GeometryBuildCount;
            owned.Shape = DebugIcon.Mark.Close;
            Assert.That(owned.GeometryReady, Is.False, "Shape changes invalidate immediately.");
            owned.PrewarmGeometry();
            Assert.That(owned.GeometryBuildCount, Is.EqualTo(count + 1));
            count = owned.GeometryBuildCount;
            owned.style.color = Color.magenta;
            yield return null; yield return null;
            owned.PrewarmGeometry();
            Assert.That(owned.GeometryBuildCount, Is.EqualTo(count + 1), "Theme/color changes rebuild once.");
            owned.PrewarmGeometry();
            Assert.That(owned.GeometryBuildCount, Is.EqualTo(count + 1));
            owned.RemoveFromHierarchy();
            Assert.That(owned.GeometryReady, Is.False, "Detached icon must not retain native VectorImage.");
            Assert.That(scope.host.IsOpen, Is.False);
        }

        private static void RequireTester() {
            if (DebugSdk.BuildType != DebugBuildType.Tester) Assert.Ignore("Requires official Tester host.");
            Assert.That(DebugToolsSdk.host, Is.Not.Null);
        }

        private sealed class FreshHost : IDisposable {
            private readonly DebugHost original;
            private readonly bool originalEnabled;
            private readonly VisualElement originalRoot;
            private readonly StyleEnum<DisplayStyle> originalDisplay;
            internal readonly DebugHost host;
            internal readonly VisualElement root;
            internal FreshHost() {
                original = DebugToolsSdk.host; originalEnabled = original.enabled;
                originalRoot = original.GetComponent<UIDocument>().rootVisualElement;
                originalDisplay = originalRoot.style.display;
                original.enabled = false; originalRoot.style.display = DisplayStyle.None;
                DebugToolsSdk.host = null;
                host = new GameObject("Debug layout warmup isolated test").AddComponent<DebugHost>();
                try {
                    var config = JsonUtility.FromJson<DebugToolsConfig>(JsonUtility.ToJson(original.config));
                    config.panel = original.config.panel; config.style = original.config.style;
                    host.Initialize(config); root = host.GetComponent<UIDocument>().rootVisualElement;
                } catch { Dispose(); throw; }
            }
            public void Dispose() {
                DebugToolsSdk.host = original;
                if (host != null) Object.DestroyImmediate(host.gameObject);
                originalRoot.style.display = originalDisplay; original.enabled = originalEnabled;
            }
        }
        private sealed class SavedPreferences : IDisposable {
            private readonly (string key, bool exists, string value)[] saved = new[] {
                DebugPrefs.Key("tab"), DebugPrefs.Key("pins"), "RiseOn.Debug.PreferenceIndex"
            }.Select(key => (key, PlayerPrefs.HasKey(key), PlayerPrefs.GetString(key))).ToArray();
            public void Dispose() {
                foreach (var item in saved) {
                    if (item.exists) PlayerPrefs.SetString(item.key, item.value); else PlayerPrefs.DeleteKey(item.key);
                }
            }
        }
    }
}