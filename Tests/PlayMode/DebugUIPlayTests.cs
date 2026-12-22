using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Tests {
    public class DebugUIPlayTests {
        [UnityTest] public IEnumerator CuratedGroupPersistsOnlyItsOwnBooleanChanges() => GroupBooleanEventIsolation(true);
        [UnityTest] public IEnumerator OthersGroupPersistsOnlyItsOwnBooleanChanges() => GroupBooleanEventIsolation(false);

        private static IEnumerator GroupBooleanEventIsolation(bool curated) {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var entry = DebugCatalog.Elements.First(element => element.Key.EndsWith(":RiseOn.Debug.Tests.Fixture.Async", System.StringComparison.Ordinal));
            var layout = new DebugLayout();
            const string groupId = "group-event-isolation";
            if (curated) layout.groups.Add(
                new DebugGroup { id = groupId, rows = new() { new DebugRow { elements = new() { entry.Key } } } });
            var preference = DebugPrefs.Key(curated ? "group:" + groupId : "category:" + layout.Category(entry));
            var saved = new[] { preference, DebugPrefs.Key("tab"), DebugPrefs.Key("pins"), "RiseOn.Debug.PreferenceIndex" }
                .ToDictionary(key => key, key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null);
            VisualElement menu = null;
            Foldout Mount() {
                menu = DebugMenu.Render(layout, false, initialSelection: curated ? "game" : "others");
                DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(menu);
                return menu.Q(entry.Key).GetFirstAncestorOfType<Foldout>();
            }
            try {
                PlayerPrefs.DeleteKey(DebugPrefs.Key("pins"));
                DebugPrefs.Write(preference, true);
                var group = Mount();
                yield return null;
                Assert.That(group.value, Is.True);
                foreach (var disclosure in new[] { false, true }) {
                    VisualElement child = disclosure ? (VisualElement)new Foldout { text = "Nested details" } : new Toggle("Nested option");
                    group.Add(child);
                    var input = (INotifyValueChanged<bool>)child;
                    var bubbled = 0;
                    group.RegisterValueChangedCallback(e => { if (e.target == child) ++bubbled; });
                    foreach (var expanded in new[] { true, false }) {
                        group.value = !expanded;
                        group.value = expanded;
                        Assert.That(DebugPrefs.Read(preference, !expanded), Is.EqualTo(expanded), "The owning group must persist both directions.");
                        foreach (var value in new[] { false, true }) {
                            input.SetValueWithoutNotify(!value);
                            input.value = value;
                            Assert.That(DebugPrefs.Read(preference, !expanded), Is.EqualTo(expanded), "Descendant " + child.GetType().Name + " must not overwrite group persistence.");
                            Assert.That(group.value, Is.EqualTo(expanded));
                        }
                    }
                    Assert.That(bubbled, Is.EqualTo(4), "The regression must exercise real descendant propagation; do not suppress child events.");
                    menu.RemoveFromHierarchy();
                    group = Mount();
                    yield return null;
                    Assert.That(group.value, Is.False, "A rebuilt menu must retain the group's own collapse, regardless of the child's last true value.");
                    group.value = true;
                    menu.RemoveFromHierarchy();
                    group = Mount();
                    yield return null;
                    Assert.That(group.value, Is.True, "The group's own expansion must also survive a rebuild.");
                }
            } finally {
                menu?.RemoveFromHierarchy();
                foreach (var item in saved) {
                    if (item.Value == null) PlayerPrefs.DeleteKey(item.Key);
                    else PlayerPrefs.SetString(item.Key, item.Value);
                }
            }
        }


        [UnityTest] public IEnumerator EditorPreviewHasOnlyFixedGameAndOthersTabsAndKeepsCuratedPlacement() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var entry = DebugCatalog.Elements.First(element => element.Key.EndsWith(":RiseOn.Debug.Tests.Fixture.Async", System.StringComparison.Ordinal));
            var group = new DebugGroup { label = "Preview group", rows = new() { new DebugRow { elements = new() { entry.Key } } } };
            var layout = new DebugLayout { groups = new() { group } };
            var holder = new VisualElement(); holder.style.width = 300; holder.style.height = 540;
            DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement.Add(holder);
            var menu = DebugMenu.Render(layout, true, initialSelection: "game"); holder.Add(menu);
            try {
                var tabs = menu.Q<VisualElement>(className: "debug-tabs");
                CollectionAssert.AreEqual(new[] { "tab-button:game", "tab-button:others" }, tabs.Children().OfType<Button>().Select(button => button.name));
                Assert.That(tabs, Is.Not.InstanceOf<ScrollView>());
                Assert.That(menu.Q(className: "debug-utilities"), Is.Null);
                Assert.That(menu.Q("tab-button:pinned"), Is.Null);
                Assert.That(menu.Query(className: "debug-tab-edge").ToList(), Is.Empty);
                Assert.That(menu.Q("game").Q(entry.Key), Is.Not.Null);
                Assert.That(menu.Q("others").Q(entry.Key), Is.Null, "Curated controls must not be duplicated in Others.");
                foreach (var dark in new[] { false, true }) {
                    DebugTheme.Apply(holder, dark); yield return null; yield return null;
                    foreach (var id in new[] { "others", "game" }) {
                        var button = menu.Q<Button>("tab-button:" + id);
                        Assert.That(button.text, Is.Empty);
                        Assert.That(button.Q<DebugIcon>().Shape, Is.EqualTo(id == "game" ? DebugIcon.Mark.Game : DebugIcon.Mark.Others));
                        Assert.That(button.worldBound.width, Is.GreaterThanOrEqualTo(43));
                        Assert.That(button.worldBound.xMax, Is.LessThanOrEqualTo(tabs.worldBound.xMax + 1));
                        Submit(button); yield return new WaitForSecondsRealtime(.35f);
                        Assert.That(tabs.Children().OfType<Button>().Single(tab => tab.ClassListContains("selected")), Is.SameAs(button));
                        Assert.That(menu.Q(id).resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                        Assert.That(menu.Q(id == "game" ? "others" : "game").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                    }
                }
                Assert.That(menu.Query<VisualElement>(entry.Key).ToList().Count, Is.EqualTo(1));
            } finally { holder.RemoveFromHierarchy(); }
        }
        [UnityTest] public IEnumerator ThemeChangesUpdateOpenMenuAndControlsWithoutRebuilding() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var host = DebugToolsSdk.host;
            var source = host.GetComponent<UIDocument>();
            var panel = Object.Instantiate(source.panelSettings);
            var owner = new GameObject("Debug theme test");
            var document = owner.AddComponent<UIDocument>(); document.panelSettings = panel;
            var root = document.rootVisualElement; root.styleSheets.Add(host.config.style);
            var menu = DebugMenu.Render(new DebugLayout(), true);
            root.Add(menu);
            var button = new Button { text = "Theme action" }; menu.Add(button);
            var input = new TextField { value = "Preserved" }; menu.Add(input);
            var calls = 0; button.clicked += () => ++calls;
            try {
                foreach (var width in new[] { 300, 360 }) {
                    root.style.width = width; root.style.height = 720;
                    DebugTheme.Apply(root, false); yield return null; yield return null;
                    var lightSurface = menu.resolvedStyle.backgroundColor;
                    var lightText = input.Q(className: "unity-base-text-field__input").resolvedStyle.color;
                    Assert.That(lightSurface.r, Is.GreaterThan(.9f)); Assert.That(lightText.r, Is.LessThan(.2f));
                    DebugTheme.Apply(root, true); yield return null; yield return null;
                    Assert.That(menu.resolvedStyle.backgroundColor.r, Is.LessThan(.2f));
                    Assert.That(input.Q(className: "unity-base-text-field__input").resolvedStyle.color.r, Is.GreaterThan(.9f));
                    Assert.That(input.value, Is.EqualTo("Preserved"));
                    Assert.That(menu.parent, Is.SameAs(root));
                    button.Focus();
                    using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = button; button.SendEvent(submit); }
                }
                Assert.That(calls, Is.EqualTo(2));
            } finally { Object.Destroy(owner); Object.Destroy(panel); }
        }
        [UnityTest] public IEnumerator CaptureDismissesSeverityAndTypedChoicesBeforeReadyAtZeroTimeScale() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            yield return OpenConsole();
            var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
            var input = DebugWidgets.Input<int>("Capture choices", "popup-capture-test", () => new[] { new DebugChoice<int>("First", 0), new DebugChoice<int>("Second", 1) }, false);
            root.Q("debug-menu").Add(input.Element);
            Time.timeScale = 0;
            try {
                foreach (var field in new[] { Severity(root), input.Element.Q<PopupField<string>>() }) {
                    Submit(field); yield return null; yield return null;
                    var popup = root.panel.visualTree.Q(className: GenericDropdownMenu.ussClassName);
                    Assert.That(popup, Is.Not.Null, field.label);
                    Assert.That(root.Contains(popup), Is.False, "Exercise a popup outside the document.");
                    DebugToolsSdk.SetCaptureMode(true);
                    Assert.That(popup.panel, Is.Null, "Dismiss before CaptureReady can become true.");
                    Assert.That(DebugToolsSdk.CaptureReady, Is.False);
                    yield return new WaitForSecondsRealtime(.25f);
                    Assert.That(DebugToolsSdk.CaptureReady, Is.True);
                    Assert.That(root.panel.visualTree.Q(className: GenericDropdownMenu.ussClassName), Is.Null);
                    Assert.That(input.Value, Is.EqualTo(0), "Cancel must not choose an item.");
                    DebugToolsSdk.SetCaptureMode(false); yield return new WaitForSecondsRealtime(.25f);
                }
            } finally { Time.timeScale = 1; if (DebugToolsSdk.IsCapturing) DebugToolsSdk.SetCaptureMode(false); input.Element.RemoveFromHierarchy(); DebugToolsSdk.Close(); }
        }
        [UnityTest] public IEnumerator ClosingMenuDismissesSeverityAndTypedChoices() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            yield return OpenConsole();
            var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
            var input = DebugWidgets.Input<int>("Close choices", "popup-close-test", () => new[] { new DebugChoice<int>("First", 0), new DebugChoice<int>("Second", 1) }, false);
            root.Q("debug-menu").Add(input.Element);
            try {
                foreach (var field in new[] { Severity(root), input.Element.Q<PopupField<string>>() }) {
                    DebugToolsSdk.Open(); yield return new WaitForSecondsRealtime(.2f);
                    Submit(field); yield return null; yield return null;
                    var popup = root.panel.visualTree.Q(className: GenericDropdownMenu.ussClassName);
                    Assert.That(popup, Is.Not.Null);
                    DebugToolsSdk.Close();
                    Assert.That(popup.panel, Is.Null);
                    yield return new WaitForSecondsRealtime(.2f);
                    DebugToolsSdk.Open(); yield return new WaitForSecondsRealtime(.2f);
                    Assert.That(root.panel.visualTree.Q(className: GenericDropdownMenu.ussClassName), Is.Null, "Reopening must not resurrect a popup.");
                }
            } finally { input.Element.RemoveFromHierarchy(); DebugToolsSdk.Close(); }
        }
        [UnityTest] public IEnumerator OpenSeverityAndTypedChoicesFollowThemeIncludingHoverAndReopen() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            yield return OpenConsole();
            var host = DebugToolsSdk.host;
            var root = host.GetComponent<UIDocument>().rootVisualElement;
            var input = DebugWidgets.Input<int>("Theme choices", "popup-theme-test", () => new[] { new DebugChoice<int>("First", 0), new DebugChoice<int>("Second", 1) }, false);
            root.Q("debug-menu").Add(input.Element);
            var otherOwner = new GameObject("Other UI panel");
            var otherPanel = Object.Instantiate(host.config.panel);
            var otherDocument = otherOwner.AddComponent<UIDocument>(); otherDocument.panelSettings = otherPanel;
            host.enabled = false;
            try {
                yield return null;
                var otherRoot = otherDocument.rootVisualElement.panel.visualTree;
                var otherSheets = otherRoot.styleSheets.count;
                foreach (var field in new[] { Severity(root), input.Element.Q<PopupField<string>>() }) {
                    foreach (var width in new[] { 300, 360 }) {
                        root.style.width = width;
                        Submit(field); yield return null; yield return null;
                        var popup = root.panel.visualTree.Q(className: GenericDropdownMenu.ussClassName);
                        Assert.That(popup, Is.Not.Null);
                        var container = popup.Q(className: GenericDropdownMenu.containerOuterUssClassName);
                        var content = popup.Q<ScrollView>().contentContainer;
                        var label = popup.Q<Label>();
                        var selected = field.value;
                        foreach (var dark in new[] { false, true, false }) {
                            DebugTheme.Apply(root, dark); DebugTheme.Apply(root.panel.visualTree, dark);
                            yield return null; yield return null;
                            Assert.That(label.resolvedStyle.color.r, dark ? Is.GreaterThan(.9f) : Is.LessThan(.2f), field.label + " text");
                            for (var ancestor = label.parent; ancestor != popup; ancestor = ancestor.parent) {
                                var background = ancestor.resolvedStyle.backgroundColor;
                                if (background.a > .9f) Assert.That(background.r, Is.EqualTo((dark ? 58f : 224f) / 255).Within(.01f).Or.EqualTo((dark ? 74f : 208f) / 255).Within(.01f), field.label + " painted background");
                            }
                            var surface = container.resolvedStyle.backgroundColor;
                            Assert.That(surface.r, Is.EqualTo((dark ? 58f : 224f) / 255).Within(.01f), field.label + " surface");
                            using (var move = NavigationMoveEvent.GetPooled(Vector2.down)) { move.target = content; content.SendEvent(move); }
                            yield return null;
                            var hover = popup.Query<VisualElement>(className: GenericDropdownMenu.itemUssClassName).ToList().Select(item => item.resolvedStyle.backgroundColor).ToArray();
                            Assert.That(hover.Any(color => Mathf.Abs(color.r - (dark ? 74f : 208f) / 255) < .01f && color.a > .9f), Is.True, field.label + " hover");
                            foreach (var item in popup.Query<VisualElement>(className: GenericDropdownMenu.itemUssClassName).ToList()) {
                                Assert.That(item.Q<Label>().resolvedStyle.color.r, dark ? Is.GreaterThan(.9f) : Is.LessThan(.2f), field.label + " item text including hover");
                                Assert.That(item.Q(className: GenericDropdownMenu.checkmarkUssClassName).resolvedStyle.unityBackgroundImageTintColor.r, dark ? Is.GreaterThan(.9f) : Is.LessThan(.2f), field.label + " checkmark including hover");
                            }
                            Assert.That(field.value, Is.EqualTo(selected));
                        }
                        using (var cancel = NavigationCancelEvent.GetPooled()) { cancel.target = content; content.SendEvent(cancel); }
                        Assert.That(popup.panel, Is.Null);
                        Submit(field); yield return null; yield return null;
                        popup = root.panel.visualTree.Q(className: GenericDropdownMenu.ussClassName);
                        Assert.That(popup, Is.Not.Null);
                        content = popup.Q<ScrollView>().contentContainer;
                        for (var i = 0; i <= field.choices.Count; ++i)
                            using (var move = NavigationMoveEvent.GetPooled(Vector2.down)) { move.target = content; content.SendEvent(move); }
                        Submit(content); yield return null;
                        Assert.That(field.value, Is.EqualTo(field.choices.Last()), "Reopened choices must still select values.");
                        if (field.label is "Theme choices") Assert.That(input.Value, Is.EqualTo(1));
                    }
                }
                Assert.That(otherRoot.ClassListContains("debug-theme"), Is.False);
                Assert.That(otherRoot.styleSheets.count, Is.EqualTo(otherSheets));
            } finally {
                root.style.width = StyleKeyword.Null;
                DebugTheme.Apply(root, DebugTheme.IsDark); DebugTheme.Apply(root.panel.visualTree, DebugTheme.IsDark);
                host.enabled = true; input.Element.RemoveFromHierarchy(); Object.Destroy(otherOwner); Object.Destroy(otherPanel); DebugToolsSdk.Close();
            }
        }
        private static PopupField<string> Severity(VisualElement root) {
            var severity = root.Q("console").Q<PopupField<string>>();
            Assert.That(severity?.label, Is.EqualTo("Severity"), "Exercise the console filter, never a preset from another tab.");
            return severity;
        }
        private static IEnumerator OpenConsole() {
            DebugToolsSdk.Open(); yield return new WaitForSecondsRealtime(.2f);
            var root = DebugToolsSdk.host.GetComponent<UIDocument>().rootVisualElement;
            Submit(root.Q<Button>("tab-button:console")); yield return new WaitForSecondsRealtime(.4f);
        }
        private static void Submit(VisualElement element) {
            element.Focus();
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = element; element.SendEvent(submit); }
        }
        [UnityTest] public IEnumerator DestroyingHostDismissesItsOpenSeverityAndTypedChoices() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            var original = DebugToolsSdk.host;
            var enabled = original.enabled; original.enabled = false;
            DebugHost temporary = null;
            try {
                foreach (var typed in new[] { false, true }) {
                    DebugToolsSdk.host = null;
                    temporary = new GameObject("Debug popup lifetime test").AddComponent<DebugHost>(); temporary.Initialize(original.config);
                    yield return OpenConsole();
                    var root = temporary.GetComponent<UIDocument>().rootVisualElement;
                    var field = Severity(root);
                    if (typed) {
                        var input = DebugWidgets.Input<int>("Lifetime choices", "popup-lifetime-test", () => new[] { new DebugChoice<int>("First", 0), new DebugChoice<int>("Second", 1) }, false);
                        root.Q("debug-menu").Add(input.Element); field = input.Element.Q<PopupField<string>>();
                    }
                    Submit(field); yield return null; yield return null;
                    var popup = root.panel.visualTree.Q(className: GenericDropdownMenu.ussClassName);
                    Assert.That(popup, Is.Not.Null);
                    // Keep the shared test host and log collector alive during isolated teardown.
                    DebugToolsSdk.host = original;
                    Object.Destroy(temporary.gameObject); yield return null; yield return null;
                    Assert.That(popup.panel, Is.Null);
                }
            } finally {
                DebugToolsSdk.host = original;
                if (temporary != null) Object.Destroy(temporary.gameObject);
                original.enabled = enabled;
            }
        }
        [UnityTest] public IEnumerator HostUsesConfiguredOrderWithoutMutatingPanelAsset() {
            if (DebugSdk.BuildType is DebugBuildType.Final) yield break;
            yield return null;
            var host = DebugToolsSdk.host;
            var document = host.GetComponent<UIDocument>();
            Assert.That(document.panelSettings, Is.Not.SameAs(host.config.panel));
            Assert.That(document.panelSettings.sortingOrder, Is.EqualTo(host.config.sortingOrder));
            Assert.That(document.rootVisualElement.ClassListContains(DebugTheme.IsDark ? "debug-dark" : "debug-light"), Is.True);
        }
    }
}