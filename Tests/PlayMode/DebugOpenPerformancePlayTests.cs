using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RiseOn.Debug.Tests {
    // Without this a project that has Bootstrap shows its startup dialogs over the tests.
    [PrebuildSetup("RiseOn.Bootstrap.Testing.BootTestSetup")]
    public sealed class DebugOpenPerformancePlayTests {
        [Serializable] private sealed class OpenSample {
            public string theme, opening, activation = "NavigationSubmitEvent";
            public double dispatchMs, eventToFirstVisibleMs, eventToFullyVisibleMs;
            public int eventFrame, firstVisibleFrame, fullyVisibleFrame, cachedCells, cachedTabs;
        }
        [Serializable] private sealed class Evidence {
            public string unity, graphics, measurement = "UI Toolkit resolved state observed once per frame; not physical input-to-photon latency";
            public List<OpenSample> samples = new();
        }

        // This measures a fresh host's FIRST user activation after its production Start.
        // It intentionally does not call Prewarm or Open before collecting the first sample.
        [UnityTest] public IEnumerator StartupPrewarmAndRepeatedBubbleActivationsReuseCachedContentAndRecordTimings() {
            RequireTester();
            var evidence = new Evidence { unity = Application.unityVersion, graphics = SystemInfo.graphicsDeviceType.ToString() };
            using (var preferences = new SavedPreferences()) {
                foreach (var dark in new[] { false, true }) {
                    using (var scope = new FreshHost()) {
                        yield return null; yield return null;
                        Assert.That(DebugToolsSdk.IsOpen, Is.False);
                        Assert.That(DebugToolsSdk.IsPrewarmed, Is.True, "Production Start must prewarm before user activation.");
                        scope.host.enabled = false; // Keep the chosen appearance stable; animation still uses LitMotion.
                        DebugTheme.Apply(scope.root, dark);
                        yield return null; yield return null;
                        var menu = scope.root.Q("debug-menu");
                        Assert.That(menu, Is.Not.Null);
                        var cells = menu.Query<VisualElement>(className: "debug-cell").ToList().ToArray();
                        var tabs = menu.Query<VisualElement>(className: "debug-tab-view").ToList().ToArray();
                        Assert.That(cells.Length, Is.GreaterThan(0), "The fixture must contain actual generated commands.");
                        Assert.That(tabs.Length, Is.GreaterThan(0));
                        Assert.That(menu.enabledInHierarchy, Is.False);
                        yield return WaitFor(() => menu.resolvedStyle.display == DisplayStyle.None, "prewarmed menu hidden");

                        for (var opening = 0; opening < 4; ++opening) {
                            var sample = new OpenSample {
                                theme = dark ? "dark" : "light", opening = opening == 0 ? "first" : "repeat-" + opening,
                                cachedCells = cells.Length, cachedTabs = tabs.Length
                            };
                            sample.eventFrame = Time.frameCount;
                            var clock = Stopwatch.StartNew();
                            Submit(scope.root.Q<Button>("debug-bubble"));
                            sample.dispatchMs = clock.Elapsed.TotalMilliseconds;
                            Assert.That(DebugToolsSdk.IsOpen, Is.True, "Bubble event must reach production Clickable.");
                            yield return ObserveVisible(menu, clock, sample);
                            Assert.That(scope.root.Q("debug-menu"), Is.SameAs(menu));
                            CollectionAssert.AreEqual(cells, menu.Query<VisualElement>(className: "debug-cell").ToList(), "Open must reuse every cached command cell.");
                            CollectionAssert.AreEqual(tabs, menu.Query<VisualElement>(className: "debug-tab-view").ToList(), "Open must reuse every cached category view.");
                            evidence.samples.Add(sample);
                            Submit(menu.Q<Button>("debug-close"));
                            Assert.That(DebugToolsSdk.IsOpen, Is.False);
                            yield return WaitFor(() => menu.resolvedStyle.display == DisplayStyle.None, "close animation");
                        }
                    }
                    yield return null;
                }
            }
            var path = Path.Combine(OutputDirectory(), "open-timings.json");
            File.WriteAllText(path, JsonUtility.ToJson(evidence, true));
            TestContext.WriteLine("DEBUG_OPEN_TIMINGS " + path);
            TestContext.WriteLine(JsonUtility.ToJson(evidence, true));
        }

        [UnityTest] public IEnumerator LightDarkAndVisibilityToggleCaptureActualRuntimePanelPixels() => CapturePanelPixels(540, 960);

        [UnityTest] public IEnumerator PhoneScaleStatsHaveWhiteGlyphFillAndReadableEdges() => CapturePanelPixels(1080, 2400);

        private static IEnumerator CapturePanelPixels(int width, int height) {
            RequireTester();
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Pixel captures require a graphics-enabled runner; timing/cache test remains separate.");
            var output = OutputDirectory();
            using (var preferences = new SavedPreferences())
            using (var scope = new FreshHost()) {
                yield return null; yield return null;
                scope.host.enabled = false;
                scope.host.config.statsAnchor = DebugAnchor.TopRight;
                scope.host.config.statsOffset = new Vector2(4, 4);
                var hud = scope.root.Q<Label>("debug-stats");
                scope.host.SetStats(true);
                var sample = width >= 1000 ? "120 FPS · 1% Low 102\nMemory 1024 MiB" : "60 FPS · 1% Low 47\nMemory 128 MiB";
                DebugHost.SetStatsText(hud, sample);
                var panel = scope.host.GetComponent<UIDocument>().panelSettings;
                // Rounded overflow clips use stencil in UI Toolkit. Match a player panel's depth/stencil target.
                var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "Debug test pixels" };
                target.Create();
                var oldTarget = panel.targetTexture;
                var oldClear = panel.clearColor;
                var oldColor = panel.colorClearValue;
                try {
                    // Only the runtime-cloned panel is redirected. No GameView/EditorPrefs/asset edits.
                    panel.targetTexture = target;
                    panel.clearColor = true; panel.colorClearValue = new Color(.3f, .4f, .5f, 1);
                    // An independent no-Debug reference, plus reversed-clear challenge,
                    // uses this exact target/readback pipeline. Never derive it from ui-hidden.
                    Color32[] clearReference = null;
                    var display = scope.root.style.display;
                    scope.root.style.display = DisplayStyle.None;
                    try {
                        panel.colorClearValue = new Color(.5f, .4f, .3f, 1);
                        yield return SettlePanel();
                        var challenge = ReadAndSavePixels(target, output, "clear-challenge");
                        panel.colorClearValue = new Color(.3f, .4f, .5f, 1);
                        yield return SettlePanel();
                        clearReference = ReadAndSavePixels(target, output, "clear-reference");
                        Assert.That(DebugPixelValidation.ClearReference(clearReference, challenge, width, height), Is.Null);
                    } finally {
                        scope.root.style.display = display;
                        panel.colorClearValue = new Color(.3f, .4f, .5f, 1);
                    }
                    var pixelChecks = new List<Action>();
                    foreach (var dark in new[] { false, true }) {
                        var theme = dark ? "dark" : "light";
                        // Compare the normal states, not the previous theme's keyboard-focused eye.
                        scope.root.Q<Button>("debug-visibility-toggle").Blur();
                        // NavigationSubmit keeps :active set briefly, even after Blur.
                        yield return new WaitForSecondsRealtime(.2f);
                        DebugTheme.Apply(scope.root, dark);
                        yield return SettlePanel();
                        var safe = scope.root.Q("debug-safe");
                        Assert.That(safe.worldBound.width, Is.EqualTo(scope.root.worldBound.width).Within(1), "RT has no device cutout.");
                        Assert.That(safe.worldBound.height, Is.EqualTo(scope.root.worldBound.height).Within(1), "RT geometry must not use Screen aspect ratio.");
                        Assert.That(hud.text, Is.EqualTo(sample));
                        Assert.That(hud.isElided, Is.False);
                        Assert.That(hud.resolvedStyle.backgroundColor.a, Is.EqualTo(.24f).Within(.005f));
                        Assert.That(hud.resolvedStyle.color.a, Is.EqualTo(1f).Within(.005f));
                        Assert.That(hud.worldBound.xMax, Is.EqualTo(safe.worldBound.xMax - scope.host.config.statsOffset.x).Within(1));
                        Assert.That(hud.worldBound.yMin, Is.EqualTo(safe.worldBound.yMin + scope.host.config.statsOffset.y).Within(1));
                        File.WriteAllText(Path.Combine(output, theme + "-hud-state.json"), JsonUtility.ToJson(new HudState {
                            text = hud.text, background = hud.resolvedStyle.backgroundColor, foreground = hud.resolvedStyle.color,
                            hud = hud.worldBound, root = scope.root.worldBound, safe = safe.worldBound,
                            screen = new Vector2(Screen.width, Screen.height), screenSafe = Screen.safeArea,
                            target = new Vector2(target.width, target.height), srgb = target.sRGB,
                            graphicsFormat = target.graphicsFormat.ToString(), colorSpace = QualitySettings.activeColorSpace.ToString()
                        }, true));
                        var bubble = scope.root.Q<Button>("debug-bubble");
                        Assert.That(bubble.resolvedStyle.backgroundColor.r, dark ? Is.LessThan(.2f) : Is.GreaterThan(.9f));
                        var icon = scope.root.Q("debug-bubble-icon").resolvedStyle.color;
                        Assert.That(dark ? icon.g : icon.r, dark ? Is.GreaterThan(.9f) : Is.LessThan(.2f));
                        var eye = scope.root.Q<Button>("debug-visibility-toggle");
                        Assert.That(eye.resolvedStyle.backgroundColor, Is.EqualTo(bubble.resolvedStyle.backgroundColor));
                        Assert.That(eye.resolvedStyle.borderTopColor, Is.EqualTo(bubble.resolvedStyle.borderTopColor));
                        Assert.That(eye.resolvedStyle.borderTopWidth, Is.EqualTo(bubble.resolvedStyle.borderTopWidth));
                        Assert.That(eye.resolvedStyle.borderTopLeftRadius, Is.EqualTo(bubble.resolvedStyle.borderTopLeftRadius));
                        Assert.That(eye.Q<DebugIcon>().resolvedStyle.color, Is.EqualTo(icon));
                        Assert.That(eye.worldBound.width, Is.EqualTo(bubble.worldBound.width).Within(1));
                        Assert.That(eye.worldBound.height, Is.EqualTo(bubble.worldBound.height).Within(1));
                        var normalPixels = SavePixels(target, output, theme + "-bubble", hud, scope.root, clearReference, pixelChecks);
                        hud.style.textShadow = new TextShadow { color = Color.clear };
                        yield return SettlePanel();
                        var noShadowPixels = SavePixels(target, output, theme + "-no-shadow", clearReference: clearReference, deferredChecks: pixelChecks);
                        var decorationBounds = hud.worldBound; var decorationCanvas = scope.root.worldBound;
                        int decorationWidth = target.width, decorationHeight = target.height;
                        bool decorationSrgb = target.sRGB && QualitySettings.activeColorSpace == ColorSpace.Linear;
                        pixelChecks.Add(() => AssertHudPixels(normalPixels, clearReference, decorationWidth, decorationHeight, decorationBounds, decorationCanvas, decorationSrgb, noShadowPixels));
                        hud.style.textShadow = StyleKeyword.Null;
                        yield return SettlePanel();
                        Submit(bubble);
                        var menu = scope.root.Q("debug-menu");
                        yield return WaitFor(() => IsFullyVisible(menu), "menu visible for pixels");
                        yield return SettlePanel();
                        // The open menu covers the stats on a phone.
                        SavePixels(target, output, theme + "-menu", clearReference: clearReference, deferredChecks: pixelChecks);
                        Submit(menu.Q<Button>("debug-close"));
                        yield return WaitFor(() => menu.resolvedStyle.display == DisplayStyle.None, "close before toggle pixels");
                        var toggle = scope.root.Q<Button>("debug-visibility-toggle");
                        Submit(toggle); yield return SettlePanel();
                        Assert.That(DebugToolsSdk.IsUiHidden, Is.True);
                        Assert.That(toggle.resolvedStyle.opacity, Is.Zero);
                        Assert.That(bubble.enabledInHierarchy, Is.False);
                        SavePixels(target, output, theme + "-ui-hidden", clearReference: clearReference, deferredChecks: pixelChecks);
                        // The invisible hit target remains available, as specified by the SDK.
                        Submit(toggle); yield return SettlePanel();
                        Assert.That(DebugToolsSdk.IsUiHidden, Is.False);
                        Assert.That(bubble.enabledInHierarchy, Is.True);
                        Assert.That(toggle.resolvedStyle.opacity, Is.EqualTo(1));
                        SavePixels(target, output, theme + "-ui-restored", hud, scope.root, clearReference, pixelChecks);
                    }
                    // Retain BOTH themes and every hidden/restored PNG even if HUD glyphs fail.
                    foreach (var check in pixelChecks) check();
                } finally {
                    panel.targetTexture = oldTarget; panel.clearColor = oldClear; panel.colorClearValue = oldColor;
                    target.Release(); Object.DestroyImmediate(target);
                }
            }
        }

        [UnityTest] public IEnumerator ConsoleFiltersGroupsAndPreservesTheSelectedTrace() {
            RequireTester();
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Graphics device needed to capture the console.");
            using var preferences = new SavedPreferences();
            using var scope = new FreshHost();
            yield return null; yield return null;
            scope.host.enabled = false;
            scope.host.SetStats(false);
            var panel = scope.host.GetComponent<UIDocument>().panelSettings;
            var oldTarget = panel.targetTexture;
            var oldClear = panel.clearColor;
            var oldColor = panel.colorClearValue;
            var target = new RenderTexture(540, 960, 24, RenderTextureFormat.ARGB32);
            target.Create();
            try {
                panel.targetTexture = target;
                panel.clearColor = true; panel.colorClearValue = new Color(.3f, .4f, .5f, 1);
                yield return SettlePanel();
                Submit(scope.root.Q<Button>("debug-bubble"));
                var menu = scope.root.Q("debug-menu");
                yield return WaitFor(() => IsFullyVisible(menu), "menu display");
                Submit(menu.Q<Button>("tab-button:console"));
                yield return SettlePanel();
                var console = menu.Q("console");
                var list = console.Q<ListView>();
                var filter = console.Q<TextField>("debug-log-search");
                var trace = console.Q<TextField>("debug-log-text");
                var group = console.Q<Button>("debug-log-collapse");
                yield return WaitFor(() => IsFullyVisible(console) && group.enabledInHierarchy, "console tab fade completed");
                var buffer = DebugLogs.Buffer;
                var marker = "SampleGame." + Guid.NewGuid().ToString("N").Substring(0, 6);
                var source = marker + ".Level.Load () (at Assets/Game/Level.cs:51)\nSampleGame.Session.Start () (at Assets/Game/Session.cs:32)";
                buffer.Add("Level loaded", source, LogType.Log);
                for (int i = 0; i < 3; i++) buffer.Add("Missing localized caption", source, LogType.Warning);
                buffer.Add("Save could not be read", source, LogType.Exception);
                buffer.Add("Using backup", source, LogType.Log);
                buffer.Add("Player spawned", source, LogType.Log);
                buffer.Add("Music started", source, LogType.Log);
                filter.value = marker;
                yield return WaitFor(() => list.itemsSource.Count == 8, "search includes stack frames");
                Submit(group);
                yield return SettlePanel();
                Assert.That(list.itemsSource.Count, Is.EqualTo(6));
                Assert.That(((DebugLogRow)list.itemsSource[1]).Count, Is.EqualTo(3));
                var errors = console.Q<Button>("debug-filter-error");
                Submit(errors); yield return SettlePanel();
                Assert.That(list.itemsSource.Count, Is.EqualTo(1));
                Assert.That(((DebugLogRow)list.itemsSource[0]).Entry.Type, Is.EqualTo(LogType.Exception));
                Submit(errors); yield return SettlePanel();
                Assert.That(list.itemsSource.Count, Is.EqualTo(6));
                var output = OutputDirectory();
                foreach (var dark in new[] { false, true }) {
                    DebugTheme.Apply(scope.root, dark);
                    yield return SettlePanel();
                    var theme = dark ? "dark" : "light";
                    Assert.That(list.worldBound.height, Is.GreaterThanOrEqualTo(96));
                    yield return new WaitForSecondsRealtime(.2f);
                    SavePixels(target, output, theme + "-logs");
                    list.SetSelection(2);
                    yield return SettlePanel();
                    StringAssert.Contains("Save could not be read", trace.value);
                    StringAssert.Contains(source, trace.value);
                    Assert.That(console.Q<Button>("debug-copy-details").enabledInHierarchy, Is.True);
                    Assert.That(list.worldBound.height, Is.GreaterThanOrEqualTo(48));
                    SavePixels(target, output, theme + "-trace");
                    var selectedRow = list.GetRootElementForIndex(2);
                    Assert.That(selectedRow, Is.Not.Null);
                    var message = selectedRow.Q<Label>(className: "debug-log-message");
                    Assert.That(message.resolvedStyle.color, Is.EqualTo(Color.white));
                    Assert.That(selectedRow.resolvedStyle.backgroundColor.b, Is.GreaterThan(selectedRow.resolvedStyle.backgroundColor.r + .2f),
                        "The selected row must use the theme accent in both themes.");
                    Submit(console.Q<Button>("debug-log-follow"));
                    yield return SettlePanel();
                    Assert.That(list.selectedIndex, Is.EqualTo(-1));
                }
                list.SetSelection(2); yield return SettlePanel();
                for (int i = 0; i < 20; i++) buffer.Add("Spawned item " + i, source, LogType.Log);
                yield return WaitFor(() => list.itemsSource.Count == 26, "streaming while reading");
                Assert.That(list.selectedIndex, Is.EqualTo(2));
                StringAssert.Contains("Save could not be read", trace.value);
                filter.value = "Missing localized caption";
                yield return SettlePanel();
                Assert.That(list.selectedIndex, Is.EqualTo(-1));
                Assert.That(trace.value, Is.Empty);
                Assert.That(console.Q<Button>("debug-copy-details").enabledInHierarchy, Is.False);
            } finally {
                panel.targetTexture = oldTarget; panel.clearColor = oldClear; panel.colorClearValue = oldColor;
                target.Release(); Object.DestroyImmediate(target);
            }
        }

        private static IEnumerator ObserveVisible(VisualElement menu, Stopwatch clock, OpenSample sample) {
            yield return WaitFor(() => {
                return menu.panel != null && menu.enabledInHierarchy && menu.resolvedStyle.display == DisplayStyle.Flex
                    && menu.resolvedStyle.opacity > .01f && menu.worldBound.width > 0 && menu.worldBound.height > 0;
            }, "first visible menu state");
            sample.eventToFirstVisibleMs = clock.Elapsed.TotalMilliseconds;
            sample.firstVisibleFrame = Time.frameCount;
            yield return WaitFor(() => IsFullyVisible(menu), "fully visible menu state");
            sample.eventToFullyVisibleMs = clock.Elapsed.TotalMilliseconds;
            sample.fullyVisibleFrame = Time.frameCount;
            Assert.That(double.IsNaN(sample.eventToFullyVisibleMs) || double.IsInfinity(sample.eventToFullyVisibleMs), Is.False);
            // No upper-bound or first-vs-repeat ratio assertion: host load and frame rate vary.
        }
        private static bool IsFullyVisible(VisualElement menu) => menu.panel != null && menu.enabledInHierarchy
            && menu.resolvedStyle.display == DisplayStyle.Flex && menu.resolvedStyle.opacity >= .999f
            && menu.worldBound.width > 0 && menu.worldBound.height > 0;
        private static IEnumerator WaitFor(Func<bool> predicate, string stage) {
            var deadline = Time.realtimeSinceStartupAsDouble + 10;
            while (!predicate()) {
                Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline), "Liveness timeout: " + stage);
                yield return null;
            }
        }
        private static IEnumerator SettlePanel() {
            // Read the preceding rendered panel frame, avoiding WaitForEndOfFrame (hangs in batchmode).
            yield return null; yield return null; yield return null;
        }
        private static void Submit(VisualElement target) {
            Assert.That(target, Is.Not.Null); Assert.That(target.enabledInHierarchy, Is.True);
            target.Focus();
            using var submit = NavigationSubmitEvent.GetPooled(); submit.target = target; target.SendEvent(submit);
        }
        [Serializable] private sealed class HudState {
            public string text, graphicsFormat, colorSpace;
            public Color background, foreground;
            public Rect hud, root, safe, screenSafe;
            public Vector2 screen, target;
            public bool srgb;
        }
        private static Color32[] ReadAndSavePixels(RenderTexture target, string output, string name) {
            var old = RenderTexture.active;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try {
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); texture.Apply();
                // Save BEFORE validation, including transparent/bad reference failures.
                var path = Path.Combine(output, name + ".png");
                File.WriteAllBytes(path, texture.EncodeToPNG()); TestContext.WriteLine("DEBUG_PANEL_PIXELS " + path);
                return texture.GetPixels32();
            } finally { RenderTexture.active = old; Object.DestroyImmediate(texture); }
        }
        private static Color32[] SavePixels(RenderTexture target, string output, string name, Label hud = null,
            VisualElement root = null, Color32[] clearReference = null, List<Action> deferredChecks = null) {
            var pixels = ReadAndSavePixels(target, output, name);
            // Snapshot bounds at capture time; deferred checks must not read a later layout.
            var hudBounds = hud == null ? default : hud.worldBound;
            var canvas = root == null ? default : root.worldBound;
            bool srgb = target.sRGB && QualitySettings.activeColorSpace == ColorSpace.Linear;
            void Validate() {
                if (clearReference != null) {
                    var error = name.EndsWith("ui-hidden", StringComparison.Ordinal)
                        ? DebugPixelValidation.Hidden(pixels, clearReference, target.width, target.height)
                        : DebugPixelValidation.Visible(pixels, clearReference, target.width, target.height);
                    Assert.That(error, Is.Null, name);
                } else {
                    // Console captures have no hidden-state contract; preserve their existing gates.
                    Assert.That(pixels.Any(p => p.a != 0), Is.True, "Reject an unrendered transparent target.");
                    Assert.That(pixels.Any(p => !p.Equals(pixels[0])), Is.True, "Reject a blank/clear-only panel capture.");
                    Assert.That(name.EndsWith("ui-hidden", StringComparison.Ordinal), Is.False, "A hidden capture requires an independent reference.");
                }
                if (hud != null) AssertHudPixels(pixels, clearReference, target.width, target.height, hudBounds, canvas, srgb);
            }
            if (deferredChecks == null) Validate(); else deferredChecks.Add(Validate);
            return pixels;
        }
        private static void AssertHudPixels(Color32[] pixels, Color32[] clearReference, int width, int height, Rect bounds, Rect canvas, bool srgb, Color32[] noShadow = null) {
            Assert.That(canvas.width, Is.GreaterThan(0)); Assert.That(canvas.height, Is.GreaterThan(0));
            Assert.That(bounds.xMax, Is.EqualTo(canvas.xMax - 4).Within(1), "HUD must stay at the configured top-right anchor.");
            Assert.That(bounds.yMin, Is.EqualTo(canvas.yMin + 4).Within(1), "HUD must stay at the configured top-right anchor.");
            float sx = width / canvas.width, sy = height / canvas.height;
            int x0 = Mathf.FloorToInt((bounds.xMin - canvas.xMin) * sx);
            int x1 = Mathf.CeilToInt((bounds.xMax - canvas.xMin) * sx);
            int y0 = Mathf.FloorToInt((bounds.yMin - canvas.yMin) * sy);
            int y1 = Mathf.CeilToInt((bounds.yMax - canvas.yMin) * sy);
            Assert.That(DebugPixelValidation.Hud(pixels, clearReference, width, height, x0, y0, x1, y1, .24, srgb), Is.Null);
            if (noShadow != null) Assert.That(DebugPixelValidation.HudDecorations(pixels, noShadow, clearReference, width, height, x0, y0, x1, y1, .24, srgb), Is.Null);
        }
        private static string OutputDirectory() {
            var root = Environment.GetEnvironmentVariable("RISEON_DEBUG_PERF_EVIDENCE");
            if (string.IsNullOrWhiteSpace(root)) root = Path.Combine(Application.temporaryCachePath, "DebugOpenEvidence");
            var path = Path.Combine(root, TestContext.CurrentContext.Test.Name);
            Directory.CreateDirectory(path); return path;
        }
        private static void RequireTester() {
            if (DebugSdk.BuildType != DebugBuildType.Tester) Assert.Ignore("Requires the official Tester host.");
            Assert.That(DebugSdk.IsEnabled(DebugFeature.Commands), Is.True, "Tester commands must be enabled for meaningful cached-content coverage.");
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
                // Do not disable UIDocument: that would discard the shared host's cached tree.
                original.enabled = false; originalRoot.style.display = DisplayStyle.None;
                DebugToolsSdk.host = null;
                host = new GameObject("Debug first-open isolated test").AddComponent<DebugHost>();
                try {
                    var config = JsonUtility.FromJson<DebugToolsConfig>(JsonUtility.ToJson(original.config));
                    config.panel = original.config.panel; config.style = original.config.style; config.showVisibilityToggle = true;
                    host.Initialize(config); root = host.GetComponent<UIDocument>().rootVisualElement;
                } catch { Dispose(); throw; }
            }
            public void Dispose() {
                // Restore ownership before OnDestroy, so it cannot reset the shared log collector.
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