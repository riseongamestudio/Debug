using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Tests {
    public class DebugReviewTests {
        [UnityTest] public IEnumerator BubbleVectorIsCenteredInsideTheButton() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            for (var frame = 0; frame < 10; frame++) yield return null;
            var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
            var bubble = root.Q<Button>("debug-bubble");
            var icon = bubble.Q("debug-bubble-icon");
            Assert.That(icon.worldBound.width, Is.GreaterThan(0));
            Assert.That(Vector2.Distance(icon.worldBound.center, bubble.worldBound.center), Is.LessThan(1), "The vector box must be centered on both axes, independent of the button's text alignment.");
        }
        [UnityTest] public IEnumerator OthersKeepsActionCaptionVisibleBesidePin() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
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
                var pin = cell.Query<Button>().ToList().Single(button => button.text is "Pin");
                for (var wrapper = action.parent; wrapper != cell; wrapper = wrapper.parent) Assert.That(wrapper.worldBound.height, Is.GreaterThanOrEqualTo(action.worldBound.height), "Generated widget wrappers must not collapse and clip the action caption.");
                Assert.That(action.worldBound.height, Is.GreaterThanOrEqualTo(31), "A scroll entry must retain its action caption when more entries exceed the viewport.");
                Assert.That(cell.worldBound.height, Is.GreaterThanOrEqualTo(action.worldBound.height + pin.worldBound.height), "Pin must not displace or overlap the action.");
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
                    Press(cell.Query<Button>().ToList().First(button => button.text is "Pin"));
                    Press(menu.Q<Button>("tab-button:pinned")); yield return new WaitForSecondsRealtime(.4f);
                    Press(cell.Query<Button>().ToList().First(button => button.text is "Custom execute"));
                    Assert.That(live, Is.EqualTo(1));
                    Press(cell.Query<Button>().ToList().First(button => button.text is "Unpin"));
                    Press(menu.Q<Button>("tab-button:others")); yield return new WaitForSecondsRealtime(.4f);
                    Press(cell.Query<Button>().ToList().First(button => button.text is "Custom execute"));
                    Assert.That(live, Is.EqualTo(1));
                }
                Assert.That(calls, Is.EqualTo(6)); Assert.That(factories, Is.EqualTo(7)); Assert.That(disposed, Is.EqualTo(6));
            } finally { menu.RemoveFromHierarchy(); }
            Assert.That(live, Is.Zero); Assert.That(disposed, Is.EqualTo(factories));
        }

        [UnityTest] public IEnumerator TabFadeUsesUnscaledTimeAndLatestSelectionWithoutDetachingContent() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var layout = new DebugLayout { tabs = new() { new DebugTab { id = "review-a" }, new DebugTab { id = "review-b" }, new DebugTab { id = "review-c" } } };
            var menu = DebugMenu.Render(layout, false, initialSelection: "review-a");
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
            var detached = 0; menu.Q("review-a").RegisterCallback<DetachFromPanelEvent>(_ => ++detached);
            var content = menu.Q("review-a").GetFirstAncestorOfType<ScrollView>();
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