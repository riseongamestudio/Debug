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

        [UnityTest] public IEnumerator FixedTabsStayVisibleAndDistinctAtPhoneWidth() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            using var prefs = new MenuPreferences();
            var menu = DebugMenu.Render(new DebugLayout(), false, initialSelection: "game");
            var holder = new VisualElement { style = { position = Position.Absolute, width = 300, height = 568 } };
            holder.Add(menu);
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(holder);
            try {
                yield return null; yield return null;
                var buttons = menu.Q(className: "debug-navigation").Query<Button>().ToList();
                var utilities = menu.Q(className: "debug-utilities");
                Assert.That(menu.Q(className: "debug-tabs").childCount, Is.EqualTo(3));
                Assert.That(utilities.childCount, Is.EqualTo(DebugSdk.IsEnabled(DebugFeature.Console) ? 2 : 1));
                Assert.That(buttons.Select(b => b.Q<DebugIcon>().Shape).Distinct().Count(), Is.EqualTo(buttons.Count));
                var edge = menu.worldBound.xMin;
                foreach (var button in buttons) {
                    Assert.That(button.text, Is.Null.Or.Empty);
                    Assert.That(button.tooltip, Is.Not.Null.And.Not.Empty);
                    Assert.That(button.worldBound.width, Is.GreaterThanOrEqualTo(40));
                    Assert.That(button.worldBound.xMin, Is.GreaterThanOrEqualTo(edge - 1));
                    edge = button.worldBound.xMax;
                }
                Assert.That(edge, Is.LessThanOrEqualTo(menu.worldBound.xMax));
            } finally { holder.RemoveFromHierarchy(); }
        }

        [UnityTest] public IEnumerator TabFadeUsesUnscaledTimeAndLatestSelectionWithoutDetachingContent() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var layout = new DebugLayout();
            var menu = DebugMenu.Render(layout, false, initialSelection: "game");
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
            var detached = 0; menu.Q("game").RegisterCallback<DetachFromPanelEvent>(_ => ++detached);
            var content = menu.Q(className: "debug-content");
            Assert.That(content, Is.SameAs(menu.Q("game").parent), "The animation must own the shared tab viewport.");
            var previous = Time.timeScale;
            try {
                yield return null; Time.timeScale = 0;
                Press(menu.Q<Button>("tab-button:pinned"));
                Assert.That(menu.Q("game").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(content.enabledSelf, Is.False);
                yield return new WaitForSecondsRealtime(.06f);
                Assert.That(content.style.opacity.value, Is.InRange(.001f, .999f));
                Press(menu.Q<Button>("tab-button:game"));
                Press(menu.Q<Button>("tab-button:others"));
                yield return new WaitForSecondsRealtime(.45f);
                Assert.That(menu.Q("game").style.display.value, Is.EqualTo(DisplayStyle.None));
                Assert.That(menu.Q("pinned").style.display.value, Is.EqualTo(DisplayStyle.None));
                Assert.That(menu.Q("others").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(content.style.opacity.value, Is.EqualTo(1).Within(.001f));
                Assert.That(content.enabledSelf, Is.True); Assert.That(detached, Is.Zero);
            } finally { Time.timeScale = previous; menu.RemoveFromHierarchy(); }
        }

        [UnityTest] public IEnumerator PreviewTabFadeRequestsRepaintWithoutInvokingOwners() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var repaints = 0; var calls = 0;
            DebugCatalog.RegisterGenerated("Review.Preview", "Preview", "Review", "Element", preview => { if (!preview) ++calls; return new Label("Preview"); }, () => { ++calls; return DebugResult.Success(); }, null, "Review");
            var layout = new DebugLayout();
            var menu = DebugMenu.Render(layout, true, initialSelection: "game", repaint: () => ++repaints);
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
            try {
                yield return null;
                Press(menu.Q<Button>("tab-button:others")); yield return new WaitForSecondsRealtime(.5f);
                Assert.That(repaints, Is.GreaterThan(2)); Assert.That(calls, Is.Zero);
                Assert.That(menu.Q("others").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Press(menu.Q<Button>("tab-button:game")); yield return new WaitForSecondsRealtime(.04f);
                Press(menu.Q<Button>("tab-button:others")); yield return new WaitForSecondsRealtime(.4f);
                Assert.That(menu.Q("others").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Press(menu.Q<Button>("tab-button:game")); yield return new WaitForSecondsRealtime(.04f);
            } finally { menu.RemoveFromHierarchy(); }
        }

        [UnityTest] public IEnumerator CommandKeypadsMatchDeclaredValuesAndDigitsKeepLeadingZeros() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var id = DebugWidgets.Input<int>("Level", "Review.LevelId", null, true);
            Assert.That(id.Element.Q<IntegerField>().keyboardType, Is.EqualTo(TouchScreenKeyboardType.NumberPad));
            var signed = DebugWidgets.Input<int>("Delta", "Review.Delta", null, true, DebugInputKind.Integer);
            Assert.That(signed.Element.Q<IntegerField>().keyboardType, Is.EqualTo(TouchScreenKeyboardType.NumbersAndPunctuation));
            var scale = DebugWidgets.Input<float>("Scale", "Review.Scale", null, true, DebugInputKind.Decimal);
            Assert.That(scale.Element.Q<FloatField>().keyboardType, Is.EqualTo(TouchScreenKeyboardType.DecimalPad));
            var code = DebugWidgets.Input<string>("Code", "Review.Code", null, false, DebugInputKind.Digits);
            var field = code.Element.Q<TextField>();
            Assert.That(field.keyboardType, Is.EqualTo(TouchScreenKeyboardType.NumberPad));
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(code.Element);
            try {
                yield return null;
                field.value = "0023"; field.value = "12x";
                Assert.That(field.value, Is.EqualTo("0023")); Assert.That(code.Value, Is.EqualTo("0023"));
            } finally { code.Element.RemoveFromHierarchy(); PlayerPrefs.DeleteKey(DebugPrefs.Key("form:Review.Code")); }
            var option = DebugWidgets.Option<string>("Code", () => "", _ => { }, null, null, null, null, true, DebugInputKind.Digits);
            Assert.That(option.Q<TextField>().keyboardType, Is.EqualTo(TouchScreenKeyboardType.NumberPad));
        }

        [UnityTest] public IEnumerator CommandRowSubmitsTheCurrentIdOnlyOnceAndRespectsConfirmation() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            using var prefs = new MenuPreferences();
            const string key = "Review.SingleLevel";
            var calls = 0; var last = -1;
            DebugCatalog.RegisterGenerated(key, "Play level", "Review", "Form", preview => {
                var form = new VisualElement();
                var input = DebugWidgets.Input<int>("level", key, null, preview);
                form.Add(input.Element);
                form.Add(DebugWidgets.Action("Play level", key, () => {
                    ++calls; last = input.Value; return Task.FromResult(DebugResult.Success());
                }, null, "Play this level?", preview));
                return form;
            }, null, null, "Review");
            var holder = new VisualElement { style = { position = Position.Absolute, width = 320, height = 680 } };
            var menu = DebugMenu.Render(new DebugLayout(), false, initialSelection: "others");
            holder.Add(menu);
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(holder);
            try {
                yield return null; yield return null;
                var cell = menu.Q(key);
                var field = cell.Q<IntegerField>();
                var play = cell.Q<Button>(className: "debug-action");
                var pin = cell.Q<Button>("debug-pin:" + key);
                Assert.That(cell.Q(className: "debug-tool-label"), Is.Null);
                Assert.That(field.worldBound.center.y, Is.EqualTo(play.worldBound.center.y).Within(2));
                Assert.That(pin.worldBound.center.y, Is.EqualTo(play.worldBound.center.y).Within(2));
                Assert.That(field.worldBound.xMax, Is.LessThanOrEqualTo(play.worldBound.xMin));
                Assert.That(play.worldBound.xMax, Is.LessThanOrEqualTo(pin.worldBound.xMin));
                field.Focus(); yield return null; field.value = 23;
                using (var enter = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return })) {
                    enter.target = field; field.SendEvent(enter);
                }
                yield return null;
                Assert.IsFalse(menu.IsEditing(field));
                Assert.That(calls, Is.Zero);
                Assert.That(cell.Q(className: "debug-confirmation").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Press(cell.Q<Button>("debug-confirm:" + key));
                Assert.That((calls, last), Is.EqualTo((1, 23)));
                field.Focus(); yield return null; field.value = 47;
                Press(play); yield return null;
                Assert.IsFalse(menu.IsEditing(field));
                Press(cell.Q<Button>("debug-cancel:" + key));
                Assert.That(calls, Is.EqualTo(1));
                Press(play); Press(cell.Q<Button>("debug-confirm:" + key));
                Assert.That((calls, last), Is.EqualTo((2, 47)));
            } finally { holder.RemoveFromHierarchy(); PlayerPrefs.DeleteKey(DebugPrefs.Key("form:" + key)); }
        }

        [UnityTest] public IEnumerator ButtonGridRespectsColumnLimitAndEachTabHasItsOwnSearch() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            using var prefs = new MenuPreferences();
            var row = new DebugRow { columns = 2 };
            foreach (var label in new[] { "Next", "Prev", "Reset", "Reload" }) {
                var key = "Review.Grid." + label;
                row.elements.Add(key);
                DebugCatalog.RegisterGenerated(key, label, "Review", "Action", p =>
                    DebugWidgets.Action(label, key, () => Task.FromResult(DebugResult.Success()), null, null, p), null, null, "Review");
            }
            var layout = new DebugLayout { groups = new() { new DebugGroup { rows = new() { row } } } };
            Assert.IsEmpty(layout.Validate());
            var menu = DebugMenu.Render(layout, false, initialSelection: "game");
            var holder = new VisualElement { style = { position = Position.Absolute, width = 640, height = 650 } };
            holder.Add(menu); DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(holder);
            try {
                for (int i = 0; i < 5; i++) yield return null;
                var buttons = row.elements.Select(k => menu.Q(k).Q<Button>(className: "debug-action")).ToArray();
                Assert.That(buttons[0].worldBound.y, Is.EqualTo(buttons[1].worldBound.y).Within(1));
                Assert.That(buttons[2].worldBound.yMin, Is.GreaterThanOrEqualTo(buttons[0].worldBound.yMax));
                Assert.That(buttons[3].worldBound.x, Is.EqualTo(buttons[1].worldBound.x).Within(1));
                Assert.That(menu.worldBound.yMin - holder.worldBound.yMin, Is.EqualTo(8).Within(1));
                Assert.That(menu.ToolSearch.worldBound.yMin, Is.GreaterThanOrEqualTo(menu.Q(className: "debug-tabs").worldBound.yMax - 1));
                Assert.That(menu.Q<Button>("tab-button:pinned").tooltip, Is.EqualTo("Pinned"));
                var utilities = menu.Q(className: "debug-utilities");
                Assert.IsTrue(utilities.Contains(menu.Q<Button>("tab-button:info")));
                if (DebugSdk.IsEnabled(DebugFeature.Console)) {
                    var logs = menu.Q<Button>("tab-button:console");
                    Assert.IsTrue(utilities.Contains(logs));
                    Assert.That(logs.Q<DebugIcon>().Shape, Is.EqualTo(DebugIcon.Mark.Log));
                }
                menu.ToolSearch.value = "Reload";
                Press(menu.Q<Button>("tab-button:others"));
                Assert.That(menu.ToolSearch.value, Is.Empty);
                Press(menu.Q<Button>("tab-button:game"));
                Assert.That(menu.ToolSearch.value, Is.EqualTo("Reload"));
                Press(menu.Q<Button>("tab-button:info")); yield return null;
                Assert.That(menu.ToolSearch.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            } finally { holder.RemoveFromHierarchy(); }
        }

        private static void Press(Button button) {
            typeof(Clickable).GetMethod("Invoke", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(button.clickable, new object[] { null });
        }
    }
}