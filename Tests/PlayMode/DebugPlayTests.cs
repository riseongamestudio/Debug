using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace RiseOn.Debug.Tests {
    public class DebugPlayTests {
        [Test] public void OnlyMarketingWithoutToolsHidesBeforePanelAttachment() {
            foreach (var type in new[] { DebugBuildType.Final, DebugBuildType.Tester, DebugBuildType.Marketing }) {
                for (var mask = 0; mask < 8; ++mask) {
                    var surface = new VisualElement { pickingMode = PickingMode.Ignore };
                    var expected = type == DebugBuildType.Marketing && mask == 0;
                    var clean = DebugHost.BeginCleanPresentation(surface, type, (mask & 4) != 0, (mask & 2) != 0, (mask & 1) != 0);
                    Assert.That(clean, Is.EqualTo(expected), type + " / " + mask);
                    Assert.That(surface.panel, Is.Null);
                    Assert.That(surface.enabledSelf, Is.EqualTo(!expected));
                    Assert.That(surface.pickingMode, Is.EqualTo(PickingMode.Ignore));
                    if (expected) {
                        Assert.That(surface.style.display.value, Is.EqualTo(DisplayStyle.None));
                        Assert.That(surface.style.opacity.value, Is.Zero);
                    } else {
                        Assert.That(surface.style.display.keyword, Is.EqualTo(StyleKeyword.Null));
                        Assert.That(surface.style.opacity.keyword, Is.EqualTo(StyleKeyword.Null));
                    }
                }
            }
        }

        [UnityTest] public IEnumerator SelectionControlsHostAndEarlyCollector() {
            yield return null;
            var host = DebugToolsSdk.host;
            if (DebugSdk.BuildType is DebugBuildType.Final) {
                Assert.That(host, Is.Null); Assert.That(DebugLogs.Buffer, Is.Null);
                Assert.That(DebugSdk.IsEnabled(DebugFeature.Commands), Is.False);
                yield break;
            }
            Assert.That(host, Is.Not.Null); Assert.That(DebugLogs.Buffer, Is.Not.Null);
            Assert.That(host.IsOpen, Is.False);
            Assert.That(host.StatsVisible, Is.EqualTo(DebugSdk.BuildType is DebugBuildType.Tester && DebugSdk.IsEnabled(DebugFeature.Performance)));
            Assert.That(UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator CaptureHidesAndRestoresAllPickingAtZeroTimeScale() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            DebugToolsSdk.Open(); yield return new WaitForSecondsRealtime(.2f);
            var host = DebugToolsSdk.host; var wasStats = host.StatsVisible;
            var document = host.GetComponent<UIDocument>(); var safe = document.rootVisualElement.Q("debug-safe");
            Time.timeScale = 0;
            try {
                DebugToolsSdk.SetCaptureMode(true);
                yield return new WaitForSecondsRealtime(.25f);
                Assert.That(DebugToolsSdk.CaptureReady, Is.True);
                Assert.That(safe.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(safe.pickingMode, Is.EqualTo(PickingMode.Ignore));
                Assert.That(safe.enabledInHierarchy, Is.False);
                Assert.That(host.StatsVisible, Is.False);
                DebugToolsSdk.SetCaptureMode(false); yield return new WaitForSecondsRealtime(.25f);
                Assert.That(host.IsOpen, Is.True); Assert.That(host.StatsVisible, Is.EqualTo(wasStats));
                Assert.That(safe.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(safe.pickingMode, Is.EqualTo(PickingMode.Ignore));
                Assert.That(DebugToolsSdk.IsCapturing, Is.False);
            } finally { Time.timeScale = 1; DebugToolsSdk.Close(); }
        }

        [UnityTest] public IEnumerator OthersIsLastAndNewElementsHaveExactlyOneControl() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var layout = new DebugLayout();
            var keys = DebugCatalog.Elements.Where(e => e.Source is "RiseOn.Debug.PlayTests").Select(e => e.Key).ToArray();
            Assert.That(keys.Length, Is.GreaterThanOrEqualTo(12));
            var menu = DebugMenu.Render(layout, false);
            var document = DebugToolsSdk.host.GetComponent<UIDocument>(); document.rootVisualElement.Add(menu);
            yield return null;
            var tabs = menu.Q<ScrollView>(className: "debug-tabs").Query<Button>().ToList();
            Assert.That(tabs.Last().text, Is.EqualTo("Others"));
            foreach (var key in keys) Assert.That(menu.Query<VisualElement>(key).ToList().Count, Is.EqualTo(1));
            Assert.That(Fixture.calls, Is.Zero, "Rendering must not execute actions.");
            menu.RemoveFromHierarchy();
        }
        [UnityTest] public IEnumerator DynamicChoicesRefreshLabelsAndValuesWithoutReplayingSetter() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var current = "a"; var calls = 0;
            IReadOnlyList<DebugChoice<string>> choices = new[] { new DebugChoice<string>("First", "a") };
            var widget = DebugWidgets.Option("Choice", () => current, next => { ++calls; current = next; }, null, () => choices, null, null, false);
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(widget);
            yield return null;
            current = "b"; choices = new[] { new DebugChoice<string>("Second", "b"), new DebugChoice<string>("Third", "c") };
            yield return new WaitForSecondsRealtime(.35f);
            var popup = widget.Q<PopupField<string>>();
            Assert.That(popup.value, Is.EqualTo("Second")); Assert.That(calls, Is.Zero);
            popup.value = "Third";
            Assert.That(current, Is.EqualTo("c")); Assert.That(calls, Is.EqualTo(1));
            widget.RemoveFromHierarchy();
        }
#if UNITY_EDITOR
        [UnityTest] public IEnumerator MousePressOpensBubbleAndTripleTapRestoresCapture() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var background = InputSystem.settings.backgroundBehavior;
            var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            var eventType = typeof(PanelSettings).Assembly.GetType("UnityEngine.UIElements.DefaultEventSystem");
            var focus = eventType.GetField("IsEditorRemoteConnected", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var previous = focus.GetValue(null);
            var mouse = InputSystem.AddDevice<Mouse>("DebugAcceptanceMouse"); mouse.MakeCurrent();
            var render = new RenderTexture(Screen.width, Screen.height, 24); render.Create();
            var camera = new GameObject("Debug input acceptance camera", typeof(Camera)).GetComponent<Camera>();
            camera.targetTexture = render;
            try {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                focus.SetValue(null, (Func<bool>)(() => true));
                InputSystem.EnableDevice(mouse);
                for (var frame = 0; frame < 12; ++frame) { camera.Render(); yield return null; }
                DebugToolsSdk.Close(); yield return new WaitForSecondsRealtime(.2f);
                var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
                if (DebugSdk.BuildType == DebugBuildType.Marketing && !DebugSdk.IsEnabled(DebugFeature.Commands)
                    && !DebugSdk.IsEnabled(DebugFeature.Console) && !DebugSdk.IsEnabled(DebugFeature.Performance)) {
                    // Run this input case first in its own clean Marketing player session.
                    var safe = root.Q("debug-safe");
                    Assert.That(DebugToolsSdk.IsCapturing && DebugToolsSdk.CaptureReady, Is.True);
                    Assert.That(safe.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                    Assert.That(safe.enabledInHierarchy, Is.False);
                    Assert.That(safe.pickingMode, Is.EqualTo(PickingMode.Ignore));
                    DebugToolsSdk.SetCaptureMode(true);
                    for (var i = 0; i < 3; ++i) yield return Click(mouse, new Vector2(8, Screen.height - 8), camera);
                    Assert.That(DebugToolsSdk.IsCapturing && DebugToolsSdk.CaptureReady, Is.True, "Gameplay taps must not expose startup controls.");
                    Assert.That(DebugToolsSdk.IsOpen || DebugToolsSdk.StatsVisible, Is.False);
                    DebugToolsSdk.SetCaptureMode(false);
                    yield return new WaitForSecondsRealtime(.25f);
                    Assert.That(safe.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                    Assert.That(safe.enabledInHierarchy, Is.True);
                }
                var center = root.Q("debug-bubble").worldBound.center;
                var scale = root.resolvedStyle.width / Screen.width;
                var position = new Vector2(center.x / scale, Screen.height - center.y / scale);
                var down = 0; var up = 0; var clicked = 0;
                var bubble = root.Q<Button>("debug-bubble");
                bubble.RegisterCallback<PointerDownEvent>(_ => ++down, TrickleDown.TrickleDown); bubble.RegisterCallback<PointerUpEvent>(_ => ++up, TrickleDown.TrickleDown); bubble.clicked += () => ++clicked;
                UnityEngine.Debug.Log($"DEBUG INPUT screen={Screen.width}x{Screen.height} root={root.worldBound} bubble={bubble.worldBound} point={position} picked={root.panel.Pick(center)?.name} mouseEnabled={mouse.enabled}");
                yield return Click(mouse, position, camera);
                UnityEngine.Debug.Log($"DEBUG INPUT down={down} up={up} clicked={clicked} open={DebugToolsSdk.IsOpen} mouse={Mouse.current == mouse}");
                Assert.That(DebugToolsSdk.IsOpen, Is.True, "Native UITK dispatch must receive the bubble press.");
                DebugToolsSdk.SetCaptureMode(true); yield return new WaitForSecondsRealtime(.25f);
                for (var i = 0; i < 3; ++i) yield return Click(mouse, new Vector2(8, Screen.height - 8), camera);
                yield return new WaitForSecondsRealtime(.25f);
                Assert.That(DebugToolsSdk.IsCapturing, Is.False, "Completed Input System taps must restore Capture.");
            } finally {
                InputSystem.RemoveDevice(mouse); focus.SetValue(null, previous);
                UnityEngine.Object.Destroy(camera.gameObject); render.Release(); UnityEngine.Object.Destroy(render);
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
                if (DebugToolsSdk.IsCapturing) DebugToolsSdk.SetCaptureMode(false);
                DebugToolsSdk.Close();
            }

            static IEnumerator Click(Mouse mouse, Vector2 position, Camera camera) {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
                for (var frame = 0; frame < 2; ++frame) { camera.Render(); yield return null; }
                InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
                for (var frame = 0; frame < 4; ++frame) { camera.Render(); yield return null; }
                InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
                for (var frame = 0; frame < 4; ++frame) { camera.Render(); yield return null; }
            }
        }
#endif
    }

    internal enum FixtureMode { First, Second }
    internal static partial class Fixture {
        internal static int calls;
        [DebugAction("Button")] private static void Button() { ++calls; }
        [DebugAction("One field")] private static DebugResult One(int amount) { ++calls; return DebugResult.Success(amount.ToString()); }
        [DebugAction("Many fields")] private static Task<DebugResult> Many(int level, bool reset, float speed, string note, FixtureMode mode) { ++calls; return Task.FromResult(DebugResult.Success()); }
        [DebugAction("Async")] private static Task Async() { ++calls; return Task.CompletedTask; }
        [DebugAction("Confirm", Confirmation = "Reset this fixture?")] private static void Confirm() { ++calls; }
        [DebugOption("Toggle")] private static bool Toggle { get; set; }
        [DebugOption("Number")] private static int Number { get; set; }
        [DebugOption("Slider"), Sirenix.OdinInspector.PropertyRange(.5, 2)] private static float Slider { get; set; }
        [DebugOption("Text")] private static string Text { get; set; }
        [DebugOption("Enum")] private static FixtureMode Mode { get; set; }
        [DebugOption("Choices", Choices = nameof(Choices))] private static int Selected { get; set; }
        private static IReadOnlyList<DebugChoice<int>> Choices() { return new[] { new DebugChoice<int>("Zero", 0), new DebugChoice<int>("One", 1) }; }
        [DebugOption("Read only")] private static string ReadOnly => "Ready";
        [DebugElement("Custom")] private static VisualElement Custom() { return new Label("Custom fixture"); }
    }
}