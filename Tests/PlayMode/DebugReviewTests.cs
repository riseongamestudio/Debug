using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Tests {
    public class DebugReviewTests {
        [TestCase(156, "\ud83d\ude00")]
        [TestCase(156, "e\u0301")]
        [TestCase(154, "\ud83d\udc69\u200d\ud83d\udcbb")]
        public void StatusSummaryKeepsWholeTextElementsAndExactDetail(int prefixLength, string textElement) {
            var prefix = new string('x', prefixLength);
            var message = prefix + textElement + new string('y', 12);
            var status = new DebugWidgets.Status(); status.Set(message);
            var summary = status.Q<Label>(className: "debug-status-summary").text;
            Assert.That(summary, Is.EqualTo(prefix + "..."), "Do not retain only part of a surrogate pair, combining sequence or joined emoji.");
            Assert.That(summary.Length, Is.LessThanOrEqualTo(160));
            Assert.DoesNotThrow(() => new UTF8Encoding(false, true).GetBytes(summary), "The summary must remain well-formed Unicode.");
            Assert.That(status.Q<TextField>().value, Is.EqualTo(message), "Expanded detail must retain the original diagnostic exactly.");
        }
        [Test] public void StatusKeepsShortAndMultilineDiagnostics() {
            var status = new DebugWidgets.Status(); status.Set("Ready");
            Assert.That(status.Q<Label>(className: "debug-status-summary").text, Is.EqualTo("Ready"));
            Assert.That(status.Q<TextField>().value, Is.Empty);
            Assert.That(status.Q<Foldout>().style.display.value, Is.EqualTo(DisplayStyle.None));
            status.Set("First line\nSecond line");
            Assert.That(status.Q<Label>(className: "debug-status-summary").text, Is.EqualTo("First line"));
            Assert.That(status.Q<TextField>().value, Is.EqualTo("First line\nSecond line"));
            Assert.That(status.Q<Foldout>().style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }
        [UnityTest] public IEnumerator ShortConsoleKeepsLogListAndActionsReachableWhileInspectingDetails() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            using var prefs = new MenuPreferences();
            var parent = new VisualElement(); parent.style.position = Position.Absolute; parent.style.width = 300; parent.style.height = 300;
            var menu = DebugMenu.Render(new DebugLayout(), false, initialSelection: "console"); parent.Add(menu);
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(parent);
            try {
                var marker = "Short console " + Guid.NewGuid() + " ";
                for (var index = 0; index < 12; ++index) DebugLogs.Buffer.Add(marker + index, string.Join("\n", Enumerable.Repeat("Retained diagnostic stack frame.", 40)), LogType.Log);
                var console = menu.Q("console");
                console.Q<TextField>(className: "debug-search").value = marker;
                var list = console.Q<ListView>();
                var inspector = console.Q<ScrollView>("debug-console-inspector");
                var disclosure = console.Q<Foldout>("debug-console-details");
                var details = disclosure.Q<TextField>();
                var actions = console.Q(className: "debug-console-actions").Query<Button>().ToList();
                yield return new WaitForSecondsRealtime(.35f);
                foreach (var height in new[] { 300, 240 }) {
                    parent.style.height = height;
                    disclosure.value = false; list.ClearSelection();
                    yield return null; yield return null;
                    list.SetSelection(0);
                    yield return null; yield return null; yield return null;
                    var viewport = menu.Q(className: "debug-content").worldBound;
                    Assert.That(disclosure.value, Is.True, "Selecting a log must still open its retained full details.");
                    Assert.That(list.worldBound.height, Is.GreaterThanOrEqualTo(44), "Expanded details must leave at least one usable log row in the reduced-height sheet.");
                    CollectionAssert.AreEqual(new[] { "debug-clear-logs", "debug-copy-details", "debug-export-logs" }, actions.Select(action => action.name));
                    AssertIcon(actions[0], DebugIcon.Mark.Clear, "Clear logs");
                    AssertIcon(actions[1], DebugIcon.Mark.Copy, "Copy details");
                    AssertIcon(actions[2], DebugIcon.Mark.Export, "Export logs");
                    foreach (var action in actions) {
                        Assert.That(action.worldBound.width, Is.GreaterThan(0));
                        Assert.That(action.worldBound.height, Is.GreaterThan(0));
                        Assert.That(action.worldBound.xMin, Is.GreaterThanOrEqualTo(viewport.xMin - .5f));
                        Assert.That(action.worldBound.xMax, Is.LessThanOrEqualTo(viewport.xMax + .5f));
                        Assert.That(action.worldBound.yMin, Is.GreaterThanOrEqualTo(viewport.yMin - .5f));
                        Assert.That(action.worldBound.yMax, Is.LessThanOrEqualTo(viewport.yMax + .5f), "Clear, Copy and Export must remain reachable inside the clipped menu viewport.");
                    }
                    list.ScrollToItem(11); yield return null; yield return null;
                    var logScroll = list.Q<ScrollView>();
                    Assert.That(logScroll.scrollOffset.y, Is.GreaterThan(0), "The bounded log list must remain scrollable.");
                    var logOffset = logScroll.scrollOffset.y;
                    inspector.ScrollTo(details); details.Focus(); yield return null; yield return null;
                    var detailScroll = details.Q<ScrollView>();
                    detailScroll.scrollOffset = new Vector2(0, 200); yield return null; yield return null;
                    Assert.That(detailScroll.scrollOffset.y, Is.GreaterThan(0), "Full details must scroll independently.");
                    Assert.That(logScroll.scrollOffset.y, Is.EqualTo(logOffset).Within(.5f));
                    Assert.That(list.selectedIndex, Is.EqualTo(0), "Inspecting a retained message must preserve selection.");
                    var toggle = disclosure.Q<Toggle>(); toggle.Focus();
                    using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = toggle; toggle.SendEvent(submit); }
                    yield return null; yield return null;
                    Assert.That(disclosure.value, Is.False, "The details disclosure must remain keyboard-reachable and collapsible.");
                    Assert.That(list.worldBound.height, Is.GreaterThanOrEqualTo(44));
                }
            } finally { parent.RemoveFromHierarchy(); }
        }
        [TestCase(800, 24, 400, 420, 396)]
        [TestCase(800, 420, 400, 420, 0)]
        [TestCase(380, 0, 400, 420, 0)]
        [TestCase(600, 24, 400, 420, 196)]
        [TestCase(800, 24, 200, 280, 0)]
        [TestCase(800, 24, 400, 0, 0)]
        public void KeyboardDoesNotSubtractTheResizedSurfaceOrSafeInsetTwice(int height, int bottom, int width, int ime, int expected) {
            var safe = new Rect(12, bottom, 376, height - bottom - 30);
            Assert.AreEqual(expected, DebugHost.KeyboardOverlap(safe, 400, height, 800, new Rect(0, 0, width, ime)));
        }

        [UnityTest] public IEnumerator CachedStatsSwitchReflectsSdkChangesOnTheFirstClick() {
            if (DebugSdk.BuildType != DebugBuildType.Tester || !DebugSdk.IsEnabled(DebugFeature.Performance)) yield break;
            var previous = DebugToolsSdk.StatsVisible;
            var opened = DebugToolsSdk.IsOpen;
            try {
                DebugToolsSdk.Open();
                yield return new WaitForSecondsRealtime(.25f);
                var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
                var stats = root.Q<DebugMenu.Sheet>("debug-menu").StatsToggle;
                Assert.That(stats, Is.Not.Null);
                DebugToolsSdk.StatsVisible = true;
                Assert.That(stats.value, Is.True);
                DebugToolsSdk.StatsVisible = false;
                Assert.That(stats.value, Is.False);
                stats.value = true;
                Assert.That(DebugToolsSdk.StatsVisible, Is.True);
            } finally {
                DebugToolsSdk.StatsVisible = previous;
                if (!opened) DebugToolsSdk.Close();
            }
        }

        [UnityTest] public IEnumerator EmptyLogFilterUsesOneMessageWithOrWithoutKeyboard() {
            if (DebugSdk.BuildType is DebugBuildType.Final || !DebugSdk.IsEnabled(DebugFeature.Console)) yield break;
            using var prefs = new MenuPreferences();
            var menu = DebugMenu.Render(new DebugLayout(), false, initialSelection: "console");
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
            try {
                var search = menu.Q<TextField>("debug-log-search");
                var list = menu.Q<ListView>("debug-log-list");
                var empty = menu.Q("console").Q<Label>(className: "debug-empty");
                yield return null;
                search.value = Guid.NewGuid().ToString("N");
                foreach (var typing in new[] { false, true, false }) {
                    menu.SetKeyboard(typing, typing ? 120 : 0);
                    yield return null; yield return null;
                    Assert.That(empty.text, Is.EqualTo("No matching logs."));
                    Assert.That(empty.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                    Assert.That(list.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                    Assert.That(empty.worldBound.height, Is.GreaterThan(0));
                }
                DebugLogs.Buffer.Add(search.value, "Matching entry", LogType.Log);
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(list.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(empty.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            } finally { menu.RemoveFromHierarchy(); }
        }

        [UnityTest] public IEnumerator OptionPollingPreservesTheActiveEditorAndResumesAfterBlur() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var backing = "original";
            var option = DebugWidgets.Option("Player", () => backing, value => backing = value, null, null, null, null, false);
            var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
            root.Add(option);
            try {
                yield return null;
                var field = option.Q<TextField>();
                field.Focus();
                yield return null;
                field.value = "draft";
                Assert.That(backing, Is.EqualTo("draft"));
                backing = "remote";
                yield return new WaitForSecondsRealtime(.55f);
                Assert.That(field.value, Is.EqualTo("draft"));
                root.focusController.focusedElement?.Blur();
                yield return new WaitForSecondsRealtime(.55f);
                Assert.That(field.value, Is.EqualTo("remote"));
            } finally { option.RemoveFromHierarchy(); }
        }

        [UnityTest] public IEnumerator CommandSearchKeepsItsFieldAndContentWhenTheKeyboardOpens() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var holder = new VisualElement { style = { position = Position.Absolute, width = 400, height = 710 } };
            var menu = DebugMenu.Render(new DebugLayout(), false, initialSelection: "others");
            holder.Add(menu);
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(holder);
            try {
                var field = menu.Q<TextField>("debug-tool-search");
                Assert.IsTrue(field.hideMobileInput);
                field.value = "Quantity";
                menu.TrackEditor(field);
                menu.SetKeyboard(true, 410);
                for (var frame = 0; frame < 6; frame++) yield return null;
                var content = menu.Q(className: "debug-content");
                var close = menu.Q<Button>("debug-close");
                Assert.AreEqual(DisplayStyle.None, menu.Q(className: "debug-tabs").resolvedStyle.display);
                Assert.That(content.worldBound.height, Is.GreaterThanOrEqualTo(96));
                Assert.That(field.worldBound.xMax, Is.LessThanOrEqualTo(close.worldBound.xMin + 1));
                Assert.That(content.worldBound.yMax, Is.LessThanOrEqualTo(holder.worldBound.yMax - 410 + 1));
                menu.FinishEditing();
                menu.SetKeyboard(false, 0);
                yield return null;
                Assert.AreEqual("Quantity", field.value);
                Assert.IsFalse(menu.ClassListContains("debug-tool-typing"));
            } finally { holder.RemoveFromHierarchy(); }
        }

        [UnityTest] public IEnumerator SearchStaysMountedAndRestoresSelectionAfterTheKeyboardCloses() {
            if (DebugSdk.BuildType is DebugBuildType.Final || !DebugSdk.IsEnabled(DebugFeature.Console)) yield break;
            using var prefs = new MenuPreferences();
            var holder = new VisualElement();
            holder.style.position = Position.Absolute; holder.style.width = 376; holder.style.height = 746;
            var menu = DebugMenu.Render(new DebugLayout(), false, initialSelection: "console");
            holder.Add(menu);
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(holder);
            try {
                string marker = Guid.NewGuid().ToString("N");
                for (int i = 0; i < 24; ++i) DebugLogs.Buffer.Add(marker + i, "Search test", LogType.Log);
                var search = menu.Q<TextField>("debug-log-search");
                var list = menu.Q<ListView>("debug-log-list");
                var detail = menu.Q<TextField>("debug-log-text");
                Assert.IsTrue(search.hideMobileInput, "The keyboard must not open a second text entry over the log list.");
                search.value = marker;
                yield return new WaitForSecondsRealtime(.3f);
                list.SetSelection(0);
                yield return null; yield return null;
                var original = detail.value;
                Assert.That(original, Does.Contain(marker));
                search.Focus();
                foreach (int overlap in new[] { 396, 476, 0 }) {
                    holder.style.height = overlap == 0 ? 350 : 746;
                    menu.SetKeyboard(true, overlap);
                    for (int frame = 0; frame < 6; ++frame) yield return null;
                    Assert.AreSame(search, menu.Q<TextField>("debug-log-search"));
                    Assert.That(search.worldBound.yMin, Is.GreaterThanOrEqualTo(menu.worldBound.yMin));
                    Assert.That(search.worldBound.yMax, Is.LessThanOrEqualTo(list.worldBound.yMin + 1));
                    Assert.That(list.worldBound.width, Is.EqualTo(menu.Q(className: "debug-console").worldBound.width).Within(1));
                    Assert.That(list.worldBound.height, Is.GreaterThanOrEqualTo(96));
                    Assert.That(list.worldBound.yMax, Is.LessThanOrEqualTo(holder.worldBound.yMax - overlap + 1));
                    AssertIcon(menu.Q<Button>("debug-log-done"), DebugIcon.Mark.Check, "Finish search");
                }
                Press(menu.Q<Button>("debug-log-done"));
                holder.style.height = 746;
                menu.SetKeyboard(false, 0);
                for (int frame = 0; frame < 6; ++frame) yield return null;
                Assert.AreEqual(marker, search.value);
                Assert.AreEqual(original, detail.value);
                Assert.AreEqual(0, list.selectedIndex);
                Assert.AreEqual(0, menu.resolvedStyle.marginBottom);
                Assert.AreEqual(DisplayStyle.Flex, menu.Q<Foldout>("debug-console-details").resolvedStyle.display);
            } finally { holder.RemoveFromHierarchy(); }
        }

        private sealed class MenuPreferences : IDisposable {
            private readonly (string key, bool exists, string value)[] saved =
                new[] { DebugPrefs.Key("tab"), DebugPrefs.Key("pins"), "RiseOn.Debug.PreferenceIndex" }
                    .Select(key => (key, PlayerPrefs.HasKey(key), PlayerPrefs.GetString(key))).ToArray();

            internal MenuPreferences() => PlayerPrefs.DeleteKey(DebugPrefs.Key("pins"));
            public void Dispose() {
                foreach (var item in saved) {
                    if (item.exists) PlayerPrefs.SetString(item.key, item.value);
                    else PlayerPrefs.DeleteKey(item.key);
                }
            }
        }

        private static void AssertIcon(Button button, DebugIcon.Mark mark, string help) {
            Assert.That(button, Is.Not.Null);
            Assert.That(button.text, Is.Null.Or.Empty, button.name);
            Assert.That(button.tooltip, Is.EqualTo(help));
            Assert.That(button.focusable, Is.True);
            Assert.That(button.worldBound.width, Is.GreaterThanOrEqualTo(40), button.name);
            Assert.That(button.worldBound.height, Is.GreaterThanOrEqualTo(40), button.name);
            var icon = button.Q<DebugIcon>();
            Assert.That(icon.Shape, Is.EqualTo(mark));
            Assert.That(icon.pickingMode, Is.EqualTo(PickingMode.Ignore));
            Assert.That(icon.focusable, Is.False);
            Assert.That(icon.worldBound.width, Is.EqualTo(24).Within(1));
            Assert.That(icon.worldBound.height, Is.EqualTo(24).Within(1));
            Assert.That(Vector2.Distance(icon.worldBound.center, button.worldBound.center), Is.LessThan(1.5f), button.name);
            Assert.That(icon.resolvedStyle.color, Is.EqualTo(button.resolvedStyle.color));
        }

        [UnityTest] public IEnumerator IconControlsUseThemeAndKeyboardHintsWithoutTakingFocus() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            using var prefs = new MenuPreferences();
            var holder = new VisualElement();
            holder.style.width = 300; holder.style.height = 500;
            var menu = DebugMenu.Render(new DebugLayout(), false, initialSelection: "info");
            holder.Add(menu);
            var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
            root.Add(holder);
            try {
                var close = menu.Q<Button>("debug-close");
                var hint = menu.Q<Label>("debug-control-hint");
                var tab = menu.Q<Button>("tab-button:info");
                foreach (var dark in new[] { false, true }) {
                    DebugTheme.Apply(holder, dark);
                    yield return null; yield return null;
                    AssertIcon(close, DebugIcon.Mark.Close, "Close Debug");
                    AssertIcon(tab, DebugIcon.Mark.Info, "Info");
                    var ink = close.Q<DebugIcon>().resolvedStyle.color;
                    Assert.That(ink.a, Is.GreaterThan(.9f));
                    Assert.That(ink.r > .5f, Is.EqualTo(dark));
                    var before = close.worldBound;
                    close.Focus(); yield return null;
                    Assert.That(root.focusController.focusedElement, Is.SameAs(close));
                    Assert.That(hint.text, Is.EqualTo("Close Debug"));
                    Assert.That(close.worldBound, Is.EqualTo(before));
                    tab.Focus(); yield return null;
                    Assert.That(hint.text, Is.EqualTo("Info"));
                    Assert.That(root.focusController.focusedElement, Is.SameAs(tab));
                    var reset = menu.Q<Button>("debug-reset-preferences");
                    reset.Focus(); yield return null;
                    Assert.That(hint.text, Is.Empty);
                    Assert.That(reset.text, Is.EqualTo("Reset Debug preferences"));
                    Assert.That(reset.Q<DebugIcon>().Shape, Is.EqualTo(DebugIcon.Mark.Reset));
                    Assert.That(reset.Q<DebugIcon>().worldBound.xMax, Is.LessThanOrEqualTo(reset.worldBound.xMin + reset.resolvedStyle.paddingLeft));
                }
            } finally { holder.RemoveFromHierarchy(); }
        }

        [UnityTest] public IEnumerator BubbleVectorIsCenteredInsideTheButton() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            for (var frame = 0; frame < 10; frame++) yield return null;
            var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
            var bubble = root.Q<Button>("debug-bubble");
            var icon = bubble.Q("debug-bubble-icon");
            Assert.That(icon.worldBound.width, Is.EqualTo(20).Within(1));
            Assert.That(bubble.worldBound.width, Is.EqualTo(34).Within(1));
            Assert.That(bubble.worldBound.height, Is.EqualTo(34).Within(1));
            Assert.That(bubble.resolvedStyle.borderLeftWidth, Is.GreaterThan(0));
            Assert.That(bubble.ContainsPoint(new Vector2(.25f, .25f)), Is.False);
            Assert.That(bubble.ContainsPoint(new Vector2(17, 17)), Is.True);
            Assert.That(root.panel.Pick(bubble.worldBound.center + Vector2.right * 19), Is.Not.SameAs(bubble));
            Assert.That(Vector2.Distance(icon.worldBound.center, bubble.worldBound.center), Is.LessThan(1), "The vector box must be centered on both axes, independent of the button's text alignment.");
        }
        [UnityTest] public IEnumerator OthersKeepsActionCaptionVisibleBesidePin() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            using var prefs = new MenuPreferences();
            var key = DebugCatalog.Elements.Single(element => element.Key.EndsWith(":RiseOn.Debug.Tests.Fixture.Async", StringComparison.Ordinal)).Key;
            var menu = DebugMenu.Render(new DebugLayout(), false, initialSelection: "others");
            menu.style.height = 360; menu.style.bottom = StyleKeyword.Auto;
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
            try {
                for (var frame = 0; frame < 10; frame++) yield return null;
                var cell = menu.Q(key);
                cell.GetFirstAncestorOfType<Foldout>().SetValueWithoutNotify(true);
                yield return null;
                var action = cell.Query<Button>().ToList().Single(button => button.text is "Async");
                var pin = cell.Q<Button>("debug-pin:" + key);
                AssertIcon(pin, DebugIcon.Mark.Pin, "Pin Async");
                var scroll = cell.GetFirstAncestorOfType<ScrollView>();
                scroll.ScrollTo(cell);
                yield return null; yield return null;
                for (var wrapper = action.parent; wrapper != cell; wrapper = wrapper.parent) Assert.That(wrapper.worldBound.height, Is.GreaterThanOrEqualTo(action.worldBound.height), "Generated widget wrappers must not collapse and clip the action caption.");
                Assert.That(action.worldBound.height, Is.GreaterThanOrEqualTo(31), "A scroll entry must retain its action caption when more entries exceed the viewport.");
                foreach (var control in new[] { action, pin }) {
                    var bounds = control.worldBound;
                    Assert.That(bounds.width, Is.GreaterThan(0), control.text + " must have a resolved hit area.");
                    Assert.That(bounds.height, Is.GreaterThan(0), control.text + " must have a resolved hit area.");
                    foreach (var container in new[] { cell.worldBound, scroll.contentViewport.worldBound }) {
                        Assert.That(bounds.xMin, Is.GreaterThanOrEqualTo(container.xMin - .5f), control.text + " left edge must remain inside its cell and visible viewport.");
                        Assert.That(bounds.xMax, Is.LessThanOrEqualTo(container.xMax + .5f), control.text + " right edge must remain inside its cell and visible viewport.");
                        Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(container.yMin - .5f), control.text + " top edge must remain inside its cell and visible viewport.");
                        Assert.That(bounds.yMax, Is.LessThanOrEqualTo(container.yMax + .5f), control.text + " bottom edge must remain inside its cell and visible viewport.");
                    }
                }
                Assert.That(action.worldBound.Overlaps(pin.worldBound), Is.False, "Pin must not displace or overlap the action.");
                var caption = action.MeasureTextSize(action.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                Assert.That(caption.x, Is.GreaterThan(0), "Measure the actual resolved command caption.");
                Assert.That(caption.y, Is.GreaterThan(0), "Measure the actual resolved command caption.");
                Assert.That(action.contentRect.width, Is.GreaterThanOrEqualTo(caption.x - .5f), "The command caption must fit its content width without clipping.");
                Assert.That(action.contentRect.height, Is.GreaterThanOrEqualTo(caption.y - .5f), "The command caption must fit its content height without clipping.");
            } finally { menu.RemoveFromHierarchy(); }
        }
        [UnityTest] public IEnumerator ReadinessChangesKeepPendingSubmissionLockedUntilSuccessFailureOrCancellation() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            foreach (var ending in new[] { "success", "failure", "cancellation" }) {
                var ready = true; var calls = 0; var factories = 0;
                var done = new TaskCompletionSource<DebugResult>();
                var key = "Review.Pending." + ending;
                Func<DebugResult> availability = () => ready ? DebugResult.Success() : DebugResult.Unavailable("Loading");
                DebugCatalog.RegisterGenerated(key, "Pending", "Review", "Action", preview => {
                    ++factories;
                    return DebugWidgets.Action("Execute", key, () => { ++calls; return done.Task; }, availability, null, preview);
                }, availability, "Ready", "Review");
                var menu = DebugMenu.Render(new DebugLayout(), false, initialSelection: "others");
                DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
                try {
                    yield return null;
                    Press(menu.Q(key).Query<Button>().ToList().First(button => button.text is "Execute"));
                    ready = false; yield return new WaitForSecondsRealtime(.35f);
                    Assert.That(menu.Q(key).Query<Button>().ToList().Any(button => button.text is "Execute"), Is.False);
                    ready = true; yield return new WaitForSecondsRealtime(.65f);
                    Assert.That(factories, Is.EqualTo(2)); Assert.That(done.Task.IsCompleted, Is.False);
                    var recreated = menu.Q(key).Query<Button>().ToList().First(button => button.text is "Execute");
                    Assert.That(recreated.enabledSelf, Is.False);
                    Press(recreated);
                    Assert.That(calls, Is.EqualTo(1), "Recreated views share the pending execution lock.");
                    if (ending is "success") done.SetResult(DebugResult.Success("Done"));
                    else if (ending is "failure") done.SetException(new InvalidOperationException("Review failure"));
                    else done.SetCanceled();
                    yield return new WaitForSecondsRealtime(.35f);
                    Assert.That(recreated.enabledSelf, Is.True);
                    Assert.That(menu.Q(key).Query<Label>().ToList().Any(label => label.text.Contains(ending is "success" ? "Succeeded: Done" : ending is "failure" ? "Review failure" : "Canceled")), Is.True);
                    Press(recreated); yield return null;
                    Assert.That(calls, Is.EqualTo(2), "Only task termination releases the lock.");
                } finally {
                    done.TrySetResult(DebugResult.Success()); menu.RemoveFromHierarchy();
                }
            }
        }

        [UnityTest] public IEnumerator PinUnpinRebuildCustomContentAndDisposeEachFactoryOnce() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            using var prefs = new MenuPreferences();
            var calls = 0; var factories = 0; var disposed = 0; var live = 0;
            const string key = "Review.Custom";
            DebugCatalog.RegisterGenerated(key, "Custom", "Review", "Element", preview => {
                ++factories; ++live;
                var alive = true;
                var content = new VisualElement();
                content.Add(new Button(() => { Assert.That(alive, Is.True); ++calls; }) { text = "Custom execute" });
                content.RegisterCallback<DetachFromPanelEvent>(_ => { Assert.That(alive, Is.True); alive = false; --live; ++disposed; });
                return content;
            }, null, null, "Review");
            var menu = DebugMenu.Render(new DebugLayout(), false, initialSelection: "others");
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
            try {
                yield return null;
                var cell = menu.Q(key);
                for (var i = 0; i < 3; ++i) {
                    var pin = cell.Q<Button>("debug-pin:" + key);
                    Assert.That(pin.tooltip, Is.EqualTo("Pin Custom"));
                    Assert.That(pin.ClassListContains("debug-pinned"), Is.False);
                    Press(pin);
                    Press(menu.Q<Button>("tab-button:pinned")); yield return new WaitForSecondsRealtime(.4f);
                    Press(cell.Query<Button>().ToList().First(button => button.text is "Custom execute"));
                    Assert.That(live, Is.EqualTo(1));
                    var unpin = cell.Q<Button>("debug-pin:" + key);
                    Assert.That(unpin.ClassListContains("debug-pinned"), Is.True);
                    AssertIcon(unpin, DebugIcon.Mark.Pinned, "Unpin Custom");
                    Press(unpin);
                    Press(menu.Q<Button>("tab-button:others")); yield return new WaitForSecondsRealtime(.4f);
                    Press(cell.Query<Button>().ToList().First(button => button.text is "Custom execute"));
                    Assert.That(live, Is.EqualTo(1));
                }
                Assert.That(calls, Is.EqualTo(6)); Assert.That(factories, Is.EqualTo(7)); Assert.That(disposed, Is.EqualTo(6));
            } finally { menu.RemoveFromHierarchy(); }
            Assert.That(live, Is.Zero); Assert.That(disposed, Is.EqualTo(factories));
        }

        [UnityTest] public IEnumerator NarrowPreviewRevealsInitialAndProgrammaticallySelectedTabs() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var layout = new DebugLayout { tabs = new() {
                new DebugTab { id = "first", label = "Player tools" }, new DebugTab { id = "middle", label = "Diagnostics" },
                new DebugTab { id = "last", label = "Localization" }
            } };
            var menu = DebugMenu.Render(layout, true, initialSelection: "others");
            menu.style.width = 280; menu.style.right = StyleKeyword.Auto;
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
            var rail = menu.Q<ScrollView>(className: "debug-tabs");
            try {
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(menu.Q<Button>("tab-button:others").worldBound.xMax - menu.Q<Button>("tab-button:first").worldBound.xMin, Is.GreaterThan(rail.contentViewport.worldBound.width));
                CheckVisible("others");
                Press(menu.Q<Button>("tab-button:first")); yield return new WaitForSecondsRealtime(.4f);
                CheckVisible("first");
                Press(menu.Q<Button>("tab-button:last")); yield return new WaitForSecondsRealtime(.4f);
                CheckVisible("last");
                menu.style.width = 230; yield return new WaitForSecondsRealtime(.35f);
                CheckVisible("last");
            } finally { menu.RemoveFromHierarchy(); }
            void CheckVisible(string id) {
                var tab = menu.Q<Button>("tab-button:" + id);
                Assert.That(tab.ClassListContains("selected"), Is.True);
                Assert.That(tab.worldBound.width, Is.GreaterThan(0));
                Assert.That(tab.worldBound.height, Is.GreaterThanOrEqualTo(40));
                Assert.That(tab.worldBound.yMin, Is.GreaterThanOrEqualTo(rail.contentViewport.worldBound.yMin - 1));
                Assert.That(tab.worldBound.yMax, Is.LessThanOrEqualTo(rail.contentViewport.worldBound.yMax + 1));
                Assert.That(tab.worldBound.xMin, Is.GreaterThanOrEqualTo(rail.contentViewport.worldBound.xMin - 1));
                Assert.That(tab.worldBound.xMax, Is.LessThanOrEqualTo(rail.contentViewport.worldBound.xMax + 1));
            }
        }

        [UnityTest] public IEnumerator TabFadeUsesUnscaledTimeAndLatestSelectionWithoutDetachingContent() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var layout = new DebugLayout { tabs = new() { new DebugTab { id = "review-a" }, new DebugTab { id = "review-b" }, new DebugTab { id = "review-c" } } };
            var menu = DebugMenu.Render(layout, false, initialSelection: "review-a");
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
            var detached = 0; menu.Q("review-a").RegisterCallback<DetachFromPanelEvent>(_ => ++detached);
            var content = menu.Q(className: "debug-content");
            Assert.That(content, Is.SameAs(menu.Q("review-a").parent), "The animation must own the shared tab viewport.");
            var previous = Time.timeScale;
            try {
                yield return null; Time.timeScale = 0;
                Press(menu.Q<Button>("tab-button:review-b"));
                Assert.That(menu.Q("review-a").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(content.enabledSelf, Is.False);
                yield return new WaitForSecondsRealtime(.06f);
                Assert.That(content.style.opacity.value, Is.InRange(.001f, .999f));
                Press(menu.Q<Button>("tab-button:review-a"));
                Press(menu.Q<Button>("tab-button:review-c"));
                yield return new WaitForSecondsRealtime(.45f);
                Assert.That(menu.Q("review-a").style.display.value, Is.EqualTo(DisplayStyle.None));
                Assert.That(menu.Q("review-b").style.display.value, Is.EqualTo(DisplayStyle.None));
                Assert.That(menu.Q("review-c").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(content.style.opacity.value, Is.EqualTo(1).Within(.001f));
                Assert.That(content.enabledSelf, Is.True); Assert.That(detached, Is.Zero);
            } finally { Time.timeScale = previous; menu.RemoveFromHierarchy(); }
        }

        [UnityTest] public IEnumerator PreviewTabFadeRequestsRepaintWithoutInvokingOwners() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var repaints = 0; var calls = 0;
            DebugCatalog.RegisterGenerated("Review.Preview", "Preview", "Review", "Element", preview => { if (!preview) ++calls; return new Label("Preview"); }, () => { ++calls; return DebugResult.Success(); }, null, "Review");
            var layout = new DebugLayout { tabs = new() { new DebugTab { id = "preview-a" }, new DebugTab { id = "preview-b" } } };
            var menu = DebugMenu.Render(layout, true, initialSelection: "preview-a", repaint: () => ++repaints);
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
            try {
                yield return null;
                Press(menu.Q<Button>("tab-button:preview-b")); yield return new WaitForSecondsRealtime(.5f);
                Assert.That(repaints, Is.GreaterThan(2)); Assert.That(calls, Is.Zero);
                Assert.That(menu.Q("preview-b").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Press(menu.Q<Button>("tab-button:preview-a")); yield return new WaitForSecondsRealtime(.04f);
                Press(menu.Q<Button>("tab-button:preview-b")); yield return new WaitForSecondsRealtime(.4f);
                Assert.That(menu.Q("preview-b").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Press(menu.Q<Button>("tab-button:preview-a")); yield return new WaitForSecondsRealtime(.04f);
            } finally { menu.RemoveFromHierarchy(); }
        }

        private static void Press(Button button) {
            typeof(Clickable).GetMethod("Invoke", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(button.clickable, new object[] { null });
        }
    }
}