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
        private static IEnumerator WaitForClosedMenu(VisualElement root) {
            // IsOpen changes at the start of the fade. Its children can still be picked until display becomes None.
            var menu = root.Q<VisualElement>("debug-menu");
            if (menu == null) yield break;
            var deadline = Time.realtimeSinceStartupAsDouble + 1;
            while (menu.resolvedStyle.display != DisplayStyle.None && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(menu.resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "Previous menu did not finish closing.");
        }

        [UnityTest] public IEnumerator BubbleDragSuppressesReleaseButNotTheNextNavigationSubmit() {
            if (DebugSdk.BuildType != DebugBuildType.Tester) Assert.Ignore("Requires the isolated Tester host.");
            Assert.That(DebugToolsSdk.IsCapturing || DebugToolsSdk.IsOpen, Is.False, "Start with an ordinary closed Tester menu.");
            var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
            var bubble = root.Q<Button>("debug-bubble");
            var saved = new[] { DebugPrefs.Key("tab"), DebugPrefs.Key("bubble-x"), DebugPrefs.Key("bubble-y"),
                DebugPrefs.Key("bubble-dragged"), "RiseOn.Debug.PreferenceIndex" }
                .Select(key => (key, exists: PlayerPrefs.HasKey(key), value: PlayerPrefs.GetString(key))).ToArray();
            var changes = 0;
            var releases = 0;
            var pressed = false;
            var point = Vector2.zero;
            void Changed() => ++changes;
            void Invoked(EventBase evt) { if (evt is PointerUpEvent) ++releases; }
            void Down() {
                using var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = point, button = 0, clickCount = 1 });
                pressed = true;
                root.SendEvent(down);
            }
            void Move(Vector2 end) {
                using var move = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseDrag, mousePosition = end, delta = end - point, button = 0 });
                point = end;
                root.SendEvent(move);
            }
            void Up() {
                using var up = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = point, button = 0, clickCount = 1 });
                pressed = false;
                root.SendEvent(up);
            }
            void Submit(Button target) {
                Assert.That(root.focusController.focusedElement, Is.SameAs(target));
                using var submit = NavigationSubmitEvent.GetPooled();
                target.SendEvent(submit);
            }
            DebugToolsSdk.StateChanged += Changed;
            bubble.clickable.clickedWithEventInfo += Invoked;
            try {
                yield return null; yield return null;
                yield return WaitForClosedMenu(root);
                var origin = point = bubble.worldBound.center;
                Assert.That(root.panel.Pick(origin), Is.SameAs(bubble));
                Down();
                Assert.That(bubble.HasPointerCapture(PointerId.mousePointerId), Is.True);
                Move(origin + (origin.x > bubble.parent.worldBound.center.x ? Vector2.left : Vector2.right) * 14);
                yield return null; yield return null;
                Assert.That(Vector2.Distance(bubble.worldBound.center, point), Is.LessThan(1), "The press must reach drag tracking before Button consumes it.");
                bubble.Focus();
                Submit(bubble);
                Assert.That(changes, Is.Zero, "Submitting during a drag cannot toggle the menu.");
                // End inside the original bubble so the production Clickable must deliver the release.
                Move(origin);
                yield return null; yield return null;
                Up();
                Assert.That(releases, Is.EqualTo(1));
                Assert.That(changes, Is.Zero);
                Assert.That(DebugToolsSdk.IsOpen, Is.False);
                Assert.That(DebugPrefs.Read(DebugPrefs.Key("bubble-dragged"), false), Is.True);
                bubble.Focus();
                Submit(bubble);
                Assert.That((DebugToolsSdk.IsOpen, changes), Is.EqualTo((true, 1)));
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(bubble.resolvedStyle.visibility, Is.EqualTo(Visibility.Hidden));
                Assert.That(root.panel.Pick(origin), Is.Not.SameAs(bubble));
                var close = root.Q<Button>("debug-close");
                close.Focus();
                Submit(close);
                Assert.That((DebugToolsSdk.IsOpen, changes), Is.EqualTo((false, 2)));
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(bubble.resolvedStyle.visibility, Is.EqualTo(Visibility.Visible));
                Assert.That(root.panel.Pick(origin), Is.SameAs(bubble));
                Down(); Up();
                Assert.That((DebugToolsSdk.IsOpen, changes, releases), Is.EqualTo((true, 3, 2)), "Ordinary tap must still toggle once.");
            } finally {
                DebugToolsSdk.StateChanged -= Changed;
                bubble.clickable.clickedWithEventInfo -= Invoked;
                if (pressed) Up();
                DebugToolsSdk.Close();
                foreach (var item in saved) {
                    if (item.exists) PlayerPrefs.SetString(item.key, item.value);
                    else PlayerPrefs.DeleteKey(item.key);
                }
            }
        }

        [UnityTest] public IEnumerator BubbleTouchOwnsDragAndRestoresCancelledPosition() {
            if (DebugSdk.BuildType != DebugBuildType.Tester) Assert.Ignore("Requires the isolated Tester host.");
            Assert.That(DebugToolsSdk.IsCapturing || DebugToolsSdk.IsOpen, Is.False);
            var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
            var bubble = root.Q<Button>("debug-bubble");
            var saved = new[] { DebugPrefs.Key("tab"), DebugPrefs.Key("bubble-x"), DebugPrefs.Key("bubble-y"),
                DebugPrefs.Key("bubble-dragged"), "RiseOn.Debug.PreferenceIndex" }
                .Select(key => (key, exists: PlayerPrefs.HasKey(key), value: PlayerPrefs.GetString(key))).ToArray();
            var fingers = new UnityEngine.Touch[2];
            var held = new bool[2];
            var changes = 0;
            void Changed() => ++changes;
            void Down(int id, Vector2 point) {
                fingers[id] = new UnityEngine.Touch { fingerId = id, position = point, phase = UnityEngine.TouchPhase.Began, tapCount = 1 };
                using var down = PointerDownEvent.GetPooled(fingers[id], EventModifiers.None);
                held[id] = true;
                root.SendEvent(down);
                Assert.That(down.pointerType, Is.EqualTo(UnityEngine.UIElements.PointerType.touch));
                Assert.That(down.isPrimary, Is.EqualTo(id == 0));
            }
            void Move(int id, Vector2 point) {
                fingers[id].deltaPosition = point - fingers[id].position;
                fingers[id].position = point;
                fingers[id].phase = UnityEngine.TouchPhase.Moved;
                using var move = PointerMoveEvent.GetPooled(fingers[id], EventModifiers.None);
                root.SendEvent(move);
            }
            void End(int id, Vector2 point, bool cancel = false) {
                fingers[id].deltaPosition = point - fingers[id].position;
                fingers[id].position = point;
                fingers[id].phase = cancel ? UnityEngine.TouchPhase.Canceled : UnityEngine.TouchPhase.Ended;
                using EventBase end = cancel ? PointerCancelEvent.GetPooled(fingers[id], EventModifiers.None)
                    : PointerUpEvent.GetPooled(fingers[id], EventModifiers.None);
                held[id] = false;
                root.SendEvent(end);
            }
            DebugToolsSdk.StateChanged += Changed;
            try {
                yield return null; yield return null;
                yield return WaitForClosedMenu(root);
                var safe = bubble.parent.worldBound;
                var origin = bubble.worldBound.center;
                var direction = origin.x > safe.center.x ? Vector2.left : Vector2.right;
                var primary = PointerId.touchPointerIdBase;
                Assert.That(root.panel.Pick(origin), Is.SameAs(bubble));
                // The final up sample may be the first displacement. It is still inside the button.
                Down(0, origin);
                Assert.That(bubble.HasPointerCapture(primary), Is.True);
                var committed = origin + direction * 14;
                End(0, committed);
                Assert.That(changes, Is.Zero, "A fast touch drag must not become a tap.");
                Assert.That(DebugPrefs.Read(DebugPrefs.Key("bubble-dragged"), false), Is.True);
                yield return null; yield return null;
                Assert.That(Vector2.Distance(bubble.worldBound.center, committed), Is.LessThan(1));
                var x = DebugPrefs.Read(DebugPrefs.Key("bubble-x"), -1f);
                Assert.That(x, Is.InRange(0f, 1f));
                Down(0, committed);
                Down(1, committed);
                Move(1, safe.center);
                End(1, safe.center);
                Assert.That(bubble.HasPointerCapture(primary), Is.True);
                Assert.That(bubble.HasPointerCapture(primary + 1), Is.False);
                yield return null; yield return null;
                Assert.That(Vector2.Distance(bubble.worldBound.center, committed), Is.LessThan(1));
                Move(0, safe.center);
                yield return null; yield return null;
                Assert.That(Vector2.Distance(bubble.worldBound.center, safe.center), Is.LessThan(1));
                End(0, safe.center, true);
                yield return null; yield return null;
                Assert.That(bubble.HasPointerCapture(primary), Is.False);
                Assert.That(Vector2.Distance(bubble.worldBound.center, committed), Is.LessThan(1));
                Down(0, committed);
                Move(0, safe.center);
                root.CapturePointer(primary);
                Move(0, safe.center);
                yield return null; yield return null;
                Assert.That(root.HasPointerCapture(primary), Is.True);
                End(0, safe.center);
                yield return null; yield return null;
                Assert.That(Vector2.Distance(bubble.worldBound.center, committed), Is.LessThan(1));
                Assert.That(DebugPrefs.Read(DebugPrefs.Key("bubble-x"), -1f), Is.EqualTo(x));
                Assert.That(changes, Is.Zero);
                var corner = new Vector2(safe.xMin + 1, safe.yMax - 1);
                Down(0, committed);
                Move(0, corner);
                End(0, corner);
                yield return null; yield return null;
                Assert.That(bubble.worldBound.xMin, Is.EqualTo(safe.xMin).Within(1));
                var stackBottom = DebugToolsSdk.host.config.showVisibilityToggle
                    ? root.Q("debug-visibility-toggle").worldBound.yMax : bubble.worldBound.yMax;
                Assert.That(stackBottom, Is.EqualTo(safe.yMax).Within(1), "The complete draggable control stack must stay inside the safe area.");
                Assert.That(DebugPrefs.Read(DebugPrefs.Key("bubble-x"), -1f), Is.Zero);
                Assert.That(DebugPrefs.Read(DebugPrefs.Key("bubble-y"), -1f), Is.EqualTo(1f));
                Assert.That(changes, Is.Zero);
                var tap = bubble.worldBound.center;
                Down(0, tap);
                End(0, tap + Vector2.right * 2);
                Assert.That((DebugToolsSdk.IsOpen, changes), Is.EqualTo((true, 1)));
            } finally {
                DebugToolsSdk.StateChanged -= Changed;
                for (var id = 0; id < held.Length; ++id) {
                    if (held[id]) End(id, fingers[id].position, true);
                    if (root.HasPointerCapture(PointerId.touchPointerIdBase + id)) root.ReleasePointer(PointerId.touchPointerIdBase + id);
                }
                DebugToolsSdk.Close();
                foreach (var item in saved) {
                    if (item.exists) PlayerPrefs.SetString(item.key, item.value);
                    else PlayerPrefs.DeleteKey(item.key);
                }
            }
        }

        [UnityTest] public IEnumerator NarrowTabFocusMovesWithoutDuplicatingSelection() {
            if (DebugSdk.BuildType != DebugBuildType.Tester) Assert.Ignore("Requires the isolated Tester host.");
            var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
            var holder = new VisualElement();
            holder.style.width = 320; holder.style.height = 540;
            var layout = new DebugLayout { tabs = new() {
                new DebugTab { id = "game", label = "Game" }, new DebugTab { id = "notifications", label = "Notifications" },
                new DebugTab { id = "diagnostics", label = "Player diagnostics" }
            } };
            root.Add(holder);
            try {
                var menu = DebugMenu.Render(layout, true, initialSelection: "game");
                holder.Add(menu);
                var game = menu.Q<Button>("tab-button:game");
                var notices = menu.Q<Button>("tab-button:notifications");
                var tabs = menu.Q<ScrollView>(className: "debug-tabs");
                foreach (var dark in new[] { true, false }) {
                    DebugTheme.Apply(holder, dark);
                    game.Focus();
                    yield return null; yield return null;
                    Assert.That(root.focusController.focusedElement, Is.SameAs(game));
                    Assert.That(game.resolvedStyle.backgroundColor.a, Is.GreaterThan(.9f), "Focus must be visible even on the selected tab.");
                    Assert.That(game.resolvedStyle.borderBottomColor.a, Is.GreaterThan(.9f));
                    var mark = game.resolvedStyle.borderBottomColor;
                    var rect = notices.worldBound;
                    notices.Focus();
                    yield return null; yield return null;
                    Assert.That(root.focusController.focusedElement, Is.SameAs(notices));
                    Assert.That(game.ClassListContains("selected") && !notices.ClassListContains("selected"), Is.True);
                    Assert.That(game.resolvedStyle.borderBottomColor, Is.EqualTo(mark));
                    Assert.That(notices.resolvedStyle.borderBottomColor.a, Is.LessThan(.01f), "Only the selected tab may be underlined.");
                    Assert.That(notices.resolvedStyle.backgroundColor.a, Is.GreaterThan(.9f));
                    Assert.That(notices.worldBound, Is.EqualTo(rect));
                    Assert.That(notices.isElided || game.isElided, Is.False);
                    Assert.That(notices.worldBound.xMax, Is.LessThanOrEqualTo(tabs.contentViewport.worldBound.xMax + 1));
                }
            } finally { holder.RemoveFromHierarchy(); }
        }

        [Test] public void StatsUseRollingFrameTimesAndEvictOldHitches() {
            using var stats = new DebugStats();
            foreach (var invalid in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
                Assert.That(stats.Sample(invalid, .001f, out _), Is.False);
            string text = null;
            for (int i = 0; i < 99; ++i) stats.Sample(.01f, .001f, out text);
            StringAssert.Contains("1% Low -", text);
            stats.Sample(.1f, .001f, out text);
            StringAssert.StartsWith("10 FPS · 1% Low 10\nMemory ", text);
            stats.Sample(.05f, .001f, out text);
            StringAssert.Contains("1% Low 13\n", text);
            for (int i = 0; i < 600; ++i) stats.Sample(.02f, .001f, out text);
            StringAssert.StartsWith("50 FPS · 1% Low 50\nMemory ", text);
            Assert.That(text.Split('\n').Length, Is.EqualTo(2));
            Assert.That(text.Split('\n')[1], Does.Match(@"^Memory (N/A|<?[0-9]+([.,][0-9]+)? MiB)$"));
        }

        [Test] public void UnavailableMemoryNeverMasqueradesAsZeroMiB() {
            foreach (var bytes in new[] { long.MinValue, -1L, 0L })
                Assert.That(DebugStats.FormatMemory(bytes), Is.EqualTo("N/A"));
            foreach (var bytes in new[] { 1L, 52428L })
                Assert.That(DebugStats.FormatMemory(bytes), Is.EqualTo("<" + 0.1d.ToString("F1") + " MiB"));
            Assert.That(DebugStats.FormatMemory(52429L), Is.EqualTo(0.1d.ToString("F1") + " MiB"));
            Assert.That(DebugStats.FormatMemory(104L * 1024 * 1024), Is.EqualTo(104d.ToString("F0") + " MiB"));
            Assert.That(DebugStats.FormatMemory(0L), Is.EqualTo("N/A"), "Do not retain a stale reading.");
        }

        [UnityTest] public IEnumerator InfoActionsKeepSeparateFullHeightTargets() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var saved = new[] { DebugPrefs.Key("tab"), "RiseOn.Debug.PreferenceIndex" }
                .Select(key => (key, exists: PlayerPrefs.HasKey(key), value: PlayerPrefs.GetString(key))).ToArray();
            VisualElement menu = null;
            try {
                menu = DebugMenu.Render(new DebugLayout(), false, initialSelection: "info");
                DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
                yield return new WaitForSecondsRealtime(.35f);
                var scroll = menu.Q("info").Q<ScrollView>(className: "debug-tools-scroll");
                var actions = scroll.contentContainer.Children().OfType<Button>().ToArray();
                CollectionAssert.AreEqual(new[] { "Capture", "Reset bubble position", "Reset Debug preferences" },
                    actions.Select(action => action.text).ToArray());
                for (var i = 0; i < actions.Length; ++i) {
                    var action = actions[i];
                    Assert.That(action.ClassListContains("debug-action"), Is.True);
                    Assert.That(action.worldBound.height, Is.GreaterThanOrEqualTo(43f), "44 points with up to one point of layout rounding.");
                    Assert.That(action.isElided, Is.False);
                    if (i > 0) Assert.That(action.worldBound.yMin - actions[i - 1].worldBound.yMax, Is.GreaterThanOrEqualTo(5f));
                }
            } finally {
                menu?.RemoveFromHierarchy();
                foreach (var item in saved) {
                    if (item.exists) PlayerPrefs.SetString(item.key, item.value);
                    else PlayerPrefs.DeleteKey(item.key);
                }
            }
        }

        [UnityTest] public IEnumerator StatsStayAtTopRightAsTheSampleWidthChanges() {
            if (DebugSdk.BuildType != DebugBuildType.Tester) Assert.Ignore("Requires the isolated Tester host.");
            var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
            var holder = new VisualElement { pickingMode = PickingMode.Ignore };
            holder.style.position = Position.Absolute;
            holder.style.width = 300; holder.style.height = 140;
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("debug-stats");
            holder.Add(label); root.Add(holder);
            try {
                var defaults = new DebugToolsConfig();
                Assert.That(defaults.statsAnchor, Is.EqualTo(DebugAnchor.TopRight));
                yield return null; yield return null;
                DebugHost.PositionStats(label, defaults.statsAnchor, defaults.statsOffset, holder.layout.size);
                foreach (string text in new[] { "60 FPS · 1% Low -\nMemory N/A", "120 FPS · 1% Low 102\nMemory 1024 MiB", "9 FPS · 1% Low 6\nMemory 8 MiB" }) {
                    DebugHost.SetStatsText(label, text);
                    yield return null; yield return null;
                    Assert.That(holder.worldBound.xMax - label.worldBound.xMax, Is.EqualTo(4).Within(1));
                    Assert.That(label.worldBound.yMin - holder.worldBound.yMin, Is.EqualTo(4).Within(1));
                    Assert.That(label.worldBound.width, Is.InRange(1f, holder.worldBound.width - 4f));
                    Assert.That(label.isElided, Is.False);
                    Assert.That(label.text.Split('\n').Length, Is.EqualTo(2));
                    Assert.That(label.pickingMode, Is.EqualTo(PickingMode.Ignore));
                }
            } finally { holder.RemoveFromHierarchy(); }
        }

        [Test] public void EmptyStatsStayHiddenUntilFirstSampleWithoutOverridingParentVisibility() {
            var label = new Label { pickingMode = PickingMode.Ignore };
            DebugHost.SetStatsText(label, string.Empty);
            Assert.That(label.style.visibility.value, Is.EqualTo(Visibility.Hidden));
            Assert.That(label.text, Is.Empty);
            using var stats = new DebugStats();
            Assert.That(stats.Sample(.125f, .25f, out _), Is.False);
            Assert.That(label.style.visibility.value, Is.EqualTo(Visibility.Hidden));
            Assert.That(stats.Sample(.125f, .25f, out var sample), Is.True);
            DebugHost.SetStatsText(label, sample);
            StringAssert.Contains("FPS", label.text);
            StringAssert.StartsWith("8 FPS · 1% Low -\nMemory ", label.text);
            Assert.That(label.text.Split('\n').Length, Is.EqualTo(2));
            Assert.That(label.style.visibility.keyword, Is.EqualTo(StyleKeyword.Null));
            Assert.That(label.pickingMode, Is.EqualTo(PickingMode.Ignore));
        }

        [UnityTest] public IEnumerator TesterPortraitKeepsTabRailBelowTextAndHidesDeadGameGroup() {
            if (DebugSdk.BuildType is not DebugBuildType.Tester) yield break;
            Assert.That(DebugSdk.IsEnabled(DebugFeature.Commands), Is.True, "Use the Tester 111 fixture.");
            var entry = DebugCatalog.Elements.Single(item => item.Key.EndsWith(":RiseOn.Debug.Tests.Fixture.Async", StringComparison.Ordinal));
            Assert.That(DebugPrefs.Read(DebugPrefs.Key("pins"), "").Split('\n'), Does.Not.Contain(entry.Key), "Use clean Tester preferences.");
            var group = new DebugGroup { label = "Game", rows = new() { new DebugRow { elements = new() { entry.Key } } } };
            var layout = new DebugLayout { tabs = new() {
                new DebugTab { label = "Player tools" }, new DebugTab { label = "Diagnostics" },
                new DebugTab { id = "portrait-game", label = "Game tools", groups = new() { group } }
            } };
            Assert.That(layout.Category(entry), Does.Not.Contain("Schedule").IgnoreCase);
            var saved = new[] { DebugPrefs.Key("tab"), "RiseOn.Debug.PreferenceIndex" }
                .Select(key => (key, exists: PlayerPrefs.HasKey(key), value: PlayerPrefs.GetString(key))).ToArray();
            VisualElement menu = null;
            try {
                menu = DebugMenu.Render(layout, false, initialSelection: "portrait-game");
                menu.style.width = 326; menu.style.right = StyleKeyword.Auto;
                DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
                var rail = menu.Q<ScrollView>(className: "debug-tabs");
                var tab = menu.Q<Button>("tab-button:portrait-game");
                var view = menu.Q("portrait-game");
                var foldout = view.Q<Foldout>(group.id);
                var cell = view.Q(entry.Key);
                var empty = view.Q<Label>(className: "debug-empty");
                var search = menu.Q<TextField>(className: "debug-search");
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(rail.verticalScrollerVisibility, Is.EqualTo(ScrollerVisibility.Hidden));
                Assert.That(rail.verticalScroller.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(rail.horizontalScroller.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(rail.horizontalScroller.worldBound.height, Is.InRange(1f, 6f));
                Assert.That(tab.worldBound.height, Is.GreaterThanOrEqualTo(40f));
                Assert.That(tab.worldBound.xMin, Is.GreaterThanOrEqualTo(rail.contentViewport.worldBound.xMin - 1));
                Assert.That(tab.worldBound.xMax, Is.LessThanOrEqualTo(rail.contentViewport.worldBound.xMax + 1));
                Assert.That(tab.worldBound.yMax, Is.LessThanOrEqualTo(rail.horizontalScroller.worldBound.yMin + 1));
                Assert.That(rail.panel.Pick(tab.worldBound.center), Is.SameAs(tab));
                Assert.That(foldout.value, Is.True);
                foreach (var query in new[] { "Schedule", "aSyNc", "Schedule", "" }) {
                    search.value = query;
                    yield return null; yield return null;
                    var hit = query != "Schedule";
                    Assert.That(view.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                    Assert.That(foldout.resolvedStyle.display, Is.EqualTo(hit ? DisplayStyle.Flex : DisplayStyle.None));
                    Assert.That(cell.style.display.value, Is.EqualTo(hit ? DisplayStyle.Flex : DisplayStyle.None));
                    Assert.That(empty.resolvedStyle.display, Is.EqualTo(hit ? DisplayStyle.None : DisplayStyle.Flex));
                    var visible = hit ? cell : empty;
                    Assert.That(visible.worldBound.height, Is.GreaterThan(0));
                    Assert.That(view.Q<ScrollView>().contentViewport.worldBound.Contains(visible.worldBound.center), Is.True);
                    if (!hit) Assert.That(empty.text, Is.EqualTo("No matching tools in this tab."));
                }
            } finally {
                menu?.RemoveFromHierarchy();
                foreach (var item in saved) {
                    if (item.exists) PlayerPrefs.SetString(item.key, item.value);
                    else PlayerPrefs.DeleteKey(item.key);
                }
            }
        }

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