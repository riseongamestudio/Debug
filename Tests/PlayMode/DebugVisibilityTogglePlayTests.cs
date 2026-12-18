using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Tests {
    public sealed class DebugVisibilityTogglePlayTests {
        [UnityTest] public IEnumerator InvisibleToggleRestoresUiWhileDebugCannotOpenOrDrag() {
            if (DebugSdk.BuildType != DebugBuildType.Tester) Assert.Ignore("Requires Tester tools.");
            var host = DebugToolsSdk.host;
            var root = host.GetComponent<UIDocument>().rootVisualElement;
            var bubble = root.Q<Button>("debug-bubble");
            var toggle = root.Q<Button>("debug-visibility-toggle");
            var originalOption = host.config.showVisibilityToggle;
            var originalOpen = DebugToolsSdk.IsOpen;
            var originalBubble = DebugToolsSdk.BubbleVisible;
            try {
                host.config.showVisibilityToggle = true;
                DebugToolsSdk.SetUiHidden(false); DebugToolsSdk.Close(); DebugToolsSdk.BubbleVisible = true;
                yield return null; yield return null;
                Assert.That(toggle.worldBound.xMin, Is.EqualTo(bubble.worldBound.xMin).Within(.1f));
                Assert.That(toggle.parent.style.top.value.value - bubble.style.top.value.value, Is.EqualTo(DebugHost.BubbleSize + 4).Within(.001f));
                // UI Toolkit snaps each rendered edge independently to the device pixel grid.
                var pixel = root.panel.visualTree.worldBound.height / Screen.height;
                Assert.That(pixel, Is.GreaterThan(0));
                Assert.That(toggle.worldBound.yMin, Is.EqualTo(bubble.worldBound.yMax + 4).Within(pixel + .001f));
                Tap(root, toggle.worldBound.center); yield return null;
                Assert.That(DebugToolsSdk.IsUiHidden, Is.True);
                Assert.That(toggle.resolvedStyle.opacity, Is.Zero);
                Assert.That(root.panel.Pick(toggle.worldBound.center), Is.SameAs(toggle));
                Assert.That(bubble.enabledInHierarchy, Is.False);
                Assert.That(bubble.pickingMode, Is.EqualTo(PickingMode.Ignore));
                var bounds = bubble.worldBound;
                using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = bounds.center, button = 0 })) root.SendEvent(down);
                using (var move = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseDrag, mousePosition = bounds.center + Vector2.right * 60, button = 0 })) root.SendEvent(move);
                using (var up = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = bounds.center + Vector2.right * 60, button = 0 })) root.SendEvent(up);
                DebugToolsSdk.Open(); yield return null;
                Assert.That(DebugToolsSdk.IsOpen, Is.False);
                Assert.That(bubble.HasPointerCapture(PointerId.mousePointerId), Is.False);
                Assert.That(bubble.worldBound, Is.EqualTo(bounds));
                Tap(root, toggle.worldBound.center); yield return null;
                Assert.That(DebugToolsSdk.IsUiHidden, Is.False);
                Assert.That(bubble.enabledInHierarchy, Is.True);
                Assert.That(toggle.resolvedStyle.opacity, Is.EqualTo(1));
                host.config.showVisibilityToggle = false;
                DebugToolsSdk.BubbleVisible = true; yield return null;
                Assert.That(toggle.enabledInHierarchy, Is.False);
                Assert.That(toggle.parent.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            } finally {
                host.config.showVisibilityToggle = originalOption;
                DebugToolsSdk.SetUiHidden(false); DebugToolsSdk.BubbleVisible = originalBubble;
                if (originalOpen) DebugToolsSdk.Open(); else DebugToolsSdk.Close();
            }
        }

        [UnityTest] public IEnumerator RoundedTogglePicksOnlyPaintedFootprintVisibleAndHidden() {
            if (DebugSdk.BuildType != DebugBuildType.Tester) Assert.Ignore("Requires Tester tools.");
            var host = DebugToolsSdk.host;
            var root = host.GetComponent<UIDocument>().rootVisualElement;
            var toggle = root.Q<Button>("debug-visibility-toggle");
            var bubble = root.Q<Button>("debug-bubble");
            var originalOption = host.config.showVisibilityToggle;
            var originalHidden = DebugToolsSdk.IsUiHidden;
            var originalOpen = DebugToolsSdk.IsOpen;
            var originalBubble = DebugToolsSdk.BubbleVisible;
            var received = 0;
            var underlying = new Button(() => ++received) { name = "toggle-hit-underlying" };
            underlying.style.position = Position.Absolute;
            underlying.style.left = underlying.style.right = underlying.style.top = underlying.style.bottom = 0;
            root.Insert(0, underlying);
            try {
                host.config.showVisibilityToggle = true;
                DebugToolsSdk.Close(); DebugToolsSdk.BubbleVisible = true;
                DebugToolsSdk.SetUiHidden(false);
                yield return new WaitForSecondsRealtime(.2f);
                yield return null; yield return null;
                Assert.That(toggle.GetType(), Is.EqualTo(bubble.GetType()), "Toggle must share the bubble's rounded hit implementation.");
                Assert.That(toggle.resolvedStyle.borderTopLeftRadius, Is.EqualTo(7).Within(.01f));
                foreach (var hidden in new[] { false, true }) {
                    DebugToolsSdk.SetUiHidden(hidden); yield return null;
                    var bounds = toggle.worldBound;
                    Assert.That(bounds.width, Is.GreaterThan(14));
                    Assert.That(bounds.height, Is.GreaterThan(14));
                    Assert.That(toggle.resolvedStyle.opacity, Is.EqualTo(hidden ? 0 : 1));
                    var rejected = new[] {
                        new Vector2(bounds.xMin + .5f, bounds.yMin + .5f),
                        new Vector2(bounds.xMax - .5f, bounds.yMin + .5f),
                        new Vector2(bounds.xMin + .5f, bounds.yMax - .5f),
                        new Vector2(bounds.xMax - .5f, bounds.yMax - .5f),
                        new Vector2(bounds.center.x, (bubble.worldBound.yMax + bounds.yMin) * .5f)
                    };
                    foreach (var point in rejected) {
                        Assert.That(root.panel.Pick(point), Is.SameAs(underlying), $"Rounded corner/gap must pass through: {point}, hidden={hidden}");
                        var before = received;
                        Tap(root, point); yield return null;
                        Assert.That(received, Is.EqualTo(before + 1), "Rejected points must click the underlying control.");
                        Assert.That(DebugToolsSdk.IsUiHidden, Is.EqualTo(hidden), "Clipped corners and the gap must not toggle UI.");
                    }
                    var accepted = new[] {
                        bounds.center,
                        new Vector2(bounds.center.x, bounds.yMin + .5f),
                        new Vector2(bounds.center.x, bounds.yMax - .5f),
                        new Vector2(bounds.xMin + .5f, bounds.center.y),
                        new Vector2(bounds.xMax - .5f, bounds.center.y)
                    };
                    foreach (var point in accepted) {
                        DebugToolsSdk.SetUiHidden(hidden); yield return null;
                        Assert.That(root.panel.Pick(point), Is.SameAs(toggle), $"Painted center/edge must pick toggle: {point}, hidden={hidden}");
                        var before = received;
                        Tap(root, point); yield return null;
                        Assert.That(DebugToolsSdk.IsUiHidden, Is.EqualTo(!hidden), "Painted center/edges must toggle exactly once.");
                        Assert.That(received, Is.EqualTo(before), "Accepted toggle points must not click through.");
                    }
                }
            } finally {
                underlying.RemoveFromHierarchy();
                host.config.showVisibilityToggle = originalOption;
                DebugToolsSdk.SetUiHidden(false); DebugToolsSdk.BubbleVisible = originalBubble;
                if (originalOpen) DebugToolsSdk.Open(); else DebugToolsSdk.Close();
                DebugToolsSdk.SetUiHidden(originalHidden);
            }
        }

        [UnityTest] public IEnumerator PrewarmCachesTreeAndLightModeAppliesToBubble() {
            if (DebugSdk.BuildType != DebugBuildType.Tester) Assert.Ignore("Requires Tester tools.");
            yield return null;
            var host = DebugToolsSdk.host;
            var root = host.GetComponent<UIDocument>().rootVisualElement;
            var originalOpen = DebugToolsSdk.IsOpen;
            var enabled = host.enabled;
            try {
                host.enabled = false;
                DebugToolsSdk.Close(); yield return new WaitForSecondsRealtime(.2f);
                Assert.That(DebugToolsSdk.IsPrewarmed, Is.True, "Startup must prepare before the first user Open.");
                var cached = root.Q("debug-menu");
                Assert.That(cached.enabledInHierarchy, Is.False);
                DebugToolsSdk.Prewarm(); DebugToolsSdk.Open();
                Assert.That(root.Q("debug-menu"), Is.SameAs(cached));
                DebugToolsSdk.Close(); yield return new WaitForSecondsRealtime(.2f);
                DebugToolsSdk.Open(); Assert.That(root.Q("debug-menu"), Is.SameAs(cached));
                DebugToolsSdk.Close(); yield return new WaitForSecondsRealtime(.2f);
                DebugTheme.Apply(root, false); yield return null; yield return null;
                Assert.That(root.Q("debug-bubble").resolvedStyle.backgroundColor.r, Is.GreaterThan(.9f));
                Assert.That(root.Q("debug-bubble-icon").resolvedStyle.color.r, Is.LessThan(.2f));
                DebugTheme.Apply(root, true); yield return null; yield return null;
                Assert.That(root.Q("debug-bubble").resolvedStyle.backgroundColor.r, Is.LessThan(.2f));
            } finally {
                DebugTheme.Apply(root, DebugTheme.IsDark); host.enabled = enabled;
                if (originalOpen) DebugToolsSdk.Open(); else DebugToolsSdk.Close();
            }
        }

        private static void Tap(VisualElement root, Vector2 point) {
            using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = point, button = 0, clickCount = 1 })) root.SendEvent(down);
            using (var up = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = point, button = 0, clickCount = 1 })) root.SendEvent(up);
        }
    }
}