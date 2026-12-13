using System;
using System.Linq;
using LitMotion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    [DefaultExecutionOrder(-32000)]
    internal sealed class DebugHost : MonoBehaviour {
        [SerializeField] internal DebugToolsConfig config;
        private UIDocument document;
        private PanelSettings panel;
        private VisualElement safe, menu, bubble;
        private Label hud;
        private DebugStats stats;
        private bool initialized, menuOpen, capturing, captureReady, statsVisible, beforeMenu, beforeStats;
        private MotionHandle menuMotion, captureMotion, statsMotion;
        private Vector2 bubblePosition, pressPosition, pointerStart;
        private int dragPointer = -1, tapCount;
        private bool dragged, tapPressed, keyboardVisible;
        private bool startupCapture;
        private double lastTap;
        private Vector2 tapOrigin;
        private Rect lastSafe;
        private int lastWidth, lastHeight;
        private float nextThemeCheck;
        internal bool IsOpen => menuOpen;
        internal bool IsCapturing => capturing;
        internal bool CaptureReady => captureReady;
        internal bool StatsVisible => statsVisible;

        internal static bool BeginCleanPresentation(VisualElement surface, DebugBuildType type, bool commands, bool console, bool performance) {
            if (type != DebugBuildType.Marketing || commands || console || performance) return false;
            // Hide before attaching to the panel. There is no first-frame fade or input interception.
            surface.style.display = DisplayStyle.None;
            surface.style.opacity = 0;
            surface.pickingMode = PickingMode.Ignore;
            surface.SetEnabled(false);
            return true;
        }

        private void Awake() { if (config != null && config.panel != null) Initialize(config); }
        internal void Initialize(DebugToolsConfig settings) {
            if (initialized) return;
            if (DebugSdk.BuildType is DebugBuildType.Final) throw new InvalidOperationException("Debug host cannot run in Final.");
            if (DebugToolsSdk.host != null && DebugToolsSdk.host != this) { Destroy(gameObject); return; }
            var issues = settings.Validate(); if (issues.Length > 0) throw new InvalidOperationException(string.Join("\n", issues));
            if (settings.panel == null || settings.style == null) throw new InvalidOperationException(DebugApply.Label + " to create the panel and bind the stylesheet.");
            config = settings; initialized = true; DebugToolsSdk.host = this;
            DontDestroyOnLoad(gameObject);
            panel = Instantiate(config.panel); panel.sortingOrder = config.sortingOrder;
            document = gameObject.AddComponent<UIDocument>(); document.panelSettings = panel; document.sortingOrder = config.sortingOrder;
            var root = document.rootVisualElement; root.pickingMode = PickingMode.Ignore; root.styleSheets.Add(config.style);
            root.RegisterCallback<AttachToPanelEvent>(_ => RefreshTheme());
            RefreshTheme();
            safe = new VisualElement { name = "debug-safe", pickingMode = PickingMode.Ignore }; safe.style.position = Position.Absolute;
            startupCapture = BeginCleanPresentation(safe, DebugSdk.BuildType, DebugSdk.IsEnabled(DebugFeature.Commands),
                DebugSdk.IsEnabled(DebugFeature.Console), DebugSdk.IsEnabled(DebugFeature.Performance));
            if (startupCapture) capturing = captureReady = true;
            root.Add(safe);
            bubble = new Button(() => { if (!dragged) ShowMenu(!menuOpen); }) { name = "debug-bubble", tooltip = "Open Debug tools" };
            bubble.AddToClassList("debug-bubble"); safe.Add(bubble);
            var icon = new VisualElement { name = "debug-bubble-icon", pickingMode = PickingMode.Ignore };
            icon.style.width = 24; icon.style.height = 24; icon.style.alignSelf = Align.Center;
            icon.generateVisualContent += context => {
                var painter = context.painter2D;
                painter.strokeColor = icon.resolvedStyle.color; painter.lineWidth = 2;
                painter.lineCap = LineCap.Round; painter.lineJoin = LineJoin.Round;
                painter.BeginPath(); painter.MoveTo(new Vector2(4, 6)); painter.LineTo(new Vector2(10, 12)); painter.LineTo(new Vector2(4, 18)); painter.Stroke();
                painter.BeginPath(); painter.MoveTo(new Vector2(13, 18)); painter.LineTo(new Vector2(20, 18)); painter.Stroke();
            };
            bubble.Add(icon);
            hud = new Label { name = "debug-stats", pickingMode = PickingMode.Ignore }; hud.AddToClassList("debug-stats"); safe.Add(hud);
            hud.style.display = DisplayStyle.None; hud.style.opacity = 0;
            statsVisible = DebugSdk.BuildType is DebugBuildType.Tester && DebugSdk.IsEnabled(DebugFeature.Performance);
            bubble.RegisterCallback<PointerDownEvent>(e => {
                if (dragPointer >= 0) return;
                dragPointer = e.pointerId; dragged = false; pressPosition = e.position; pointerStart = bubblePosition; bubble.CapturePointer(e.pointerId);
            });
            bubble.RegisterCallback<PointerMoveEvent>(e => {
                if (e.pointerId != dragPointer) return;
                var delta = (Vector2)e.position - pressPosition;
                if (delta.sqrMagnitude > 36) dragged = true;
                if (!dragged) return;
                bubblePosition = ClampBubble(this, pointerStart + delta); PositionBubble();
            });
            bubble.RegisterCallback<PointerUpEvent>(e => {
                if (e.pointerId != dragPointer) return;
                bubble.ReleasePointer(dragPointer); dragPointer = -1;
                if (dragged) {
                    var span = BubbleSpan;
                    DebugPrefs.Write(DebugPrefs.Key("bubble-x"), span.x > 0 ? bubblePosition.x / span.x : 0);
                    DebugPrefs.Write(DebugPrefs.Key("bubble-y"), span.y > 0 ? bubblePosition.y / span.y : 0);
                    DebugPrefs.Write(DebugPrefs.Key("bubble-dragged"), true);
                }
            });
            bubble.RegisterCallback<PointerCaptureOutEvent>(_ => dragPointer = -1);
            safe.RegisterCallback<GeometryChangedEvent>(_ => RefreshGeometry());
            RefreshGeometry(); SetStats(statsVisible);

            static Vector2 ClampBubble(DebugHost context, Vector2 position) {
                var span = context.BubbleSpan;
                return new(Mathf.Clamp(position.x, 0, span.x), Mathf.Clamp(position.y, 0, span.y));
            }
        }
        private Vector2 BubbleSpan => new(Mathf.Max(0, safe.resolvedStyle.width - 48), Mathf.Max(0, safe.resolvedStyle.height - 48));
        internal static Vector2 Anchor(DebugAnchor anchor, Vector2 size, Vector2 item, Vector2 offset) {
            var column = (int)anchor % 3; var row = (int)anchor / 3;
            var span = Vector2.Max(Vector2.zero, size - item);
            return new Vector2(column is 0 ? offset.x : column is 1 ? span.x / 2 : span.x - offset.x, row is 0 ? offset.y : row is 1 ? span.y / 2 : span.y - offset.y);
        }
        private void PositionBubble() { bubble.style.left = bubblePosition.x; bubble.style.top = bubblePosition.y; }
        private void RefreshGeometry() {
            if (!initialized || document.rootVisualElement.panel == null) return;
            var scale = document.rootVisualElement.resolvedStyle.width / Mathf.Max(1, Screen.width);
            if (!float.IsFinite(scale) || scale <= 0) scale = 1;
            var area = Screen.safeArea;
            safe.style.left = area.xMin * scale; safe.style.right = (Screen.width - area.xMax) * scale;
            safe.style.top = (Screen.height - area.yMax) * scale; safe.style.bottom = area.yMin * scale;
            var keyboardInset = TouchScreenKeyboard.visible ? Mathf.Max(area.yMin, TouchScreenKeyboard.area.yMax) : area.yMin;
            safe.style.bottom = keyboardInset * scale;
            var size = new Vector2(area.width * scale, Mathf.Max(0, area.yMax - keyboardInset) * scale);
            var span = Vector2.Max(Vector2.zero, size - new Vector2(48, 48));
            if (dragPointer < 0) bubblePosition = DebugPrefs.Read(DebugPrefs.Key("bubble-dragged"), false) ? Vector2.Scale(span, new Vector2(DebugPrefs.Read(DebugPrefs.Key("bubble-x"), 0f), DebugPrefs.Read(DebugPrefs.Key("bubble-y"), 0f))) : Anchor(config.bubbleAnchor, size, new(48, 48), config.bubbleOffset);
            bubblePosition = new(Mathf.Clamp(bubblePosition.x, 0, span.x), Mathf.Clamp(bubblePosition.y, 0, span.y)); PositionBubble();
            var hudSize = new Vector2(float.IsFinite(hud.resolvedStyle.width) ? hud.resolvedStyle.width : 220, float.IsFinite(hud.resolvedStyle.height) ? hud.resolvedStyle.height : 44);
            var position = Anchor(config.statsAnchor, size, hudSize, config.statsOffset); hud.style.left = Mathf.Clamp(position.x, 0, Mathf.Max(0, size.x - hudSize.x)); hud.style.top = Mathf.Clamp(position.y, 0, Mathf.Max(0, size.y - hudSize.y));
            lastSafe = area; lastWidth = Screen.width; lastHeight = Screen.height;
            keyboardVisible = TouchScreenKeyboard.visible;
        }
        internal void ResetPosition() { DebugPrefs.Write(DebugPrefs.Key("bubble-dragged"), false); RefreshGeometry(); }
        internal void ShowMenu(bool open) {
            if (capturing && open) Capture(false);
            if (menuOpen == open) return;
            if (!open) DismissPopups();
            menuOpen = open;
            if (open && menu == null) { menu = DebugMenu.Render(config.layout, false); safe.Add(menu); menu.style.opacity = 0; }
            Animate(menu, open, ref menuMotion, () => { }); DebugToolsSdk.Changed();
        }
        private void RefreshTheme() {
            var root = document.rootVisualElement;
            var dark = DebugTheme.IsDark;
            DebugTheme.Apply(root, dark);
            // Unity attaches dropdowns beside the document on this host's cloned panel.
            var panelRoot = root?.panel?.visualTree;
            if (panelRoot == null) return;
            if (!panelRoot.styleSheets.Contains(config.style)) panelRoot.styleSheets.Add(config.style);
            DebugTheme.Apply(panelRoot, dark);
        }
        private void DismissPopups() {
            var root = document.rootVisualElement;
            var panelRoot = root?.panel?.visualTree;
            if (panelRoot == null) return;
            foreach (var scroll in panelRoot.Query<ScrollView>(className: GenericDropdownMenu.containerInnerUssClassName).ToList()) {
                var content = scroll.contentContainer;
                if (content.userData is not GenericDropdownMenu popup || !root.Contains(popup.targetElement)) continue;
                // Use Unity's cancel path to release focus, callbacks, and active state.
                using (var cancel = NavigationCancelEvent.GetPooled()) { cancel.target = content; content.SendEvent(cancel); }
            }
        }
        private void Animate(VisualElement element, bool visible, ref MotionHandle handle, Action completed) {
            if (element == null) { completed(); return; }
            if (handle.IsActive()) handle.Cancel();
            element.pickingMode = visible && element != safe && element != hud ? PickingMode.Position : PickingMode.Ignore;
            if (!visible) { element.SetEnabled(false); Release(element); }
            else { element.style.display = DisplayStyle.Flex; element.SetEnabled(true); }
            var opacity = element.resolvedStyle.opacity;
            handle = LMotion.Create(float.IsFinite(opacity) ? opacity : 1f, visible ? 1f : 0f, 0.15f).WithScheduler(MotionScheduler.UpdateIgnoreTimeScale).WithOnComplete(() => { if (!visible) element.style.display = DisplayStyle.None; completed(); }).Bind(value => element.style.opacity = value);
        }
        private void Release(VisualElement element) {
            if (element == null) return;
            for (var id = 0; id < 32; ++id) { var owner = element.panel?.GetCapturingElement(id); if (owner is VisualElement v && (v == element || element.Contains(v))) v.ReleasePointer(id); }
        }
        internal void SetStats(bool visible) {
            statsVisible = visible && DebugSdk.IsEnabled(DebugFeature.Performance);
            var show = statsVisible && !capturing;
            if (!show) { stats?.Dispose(); stats = null; }
            else stats ??= new DebugStats();
            Animate(hud, show, ref statsMotion, () => { });
        }
        internal void Capture(bool active) {
            if (capturing == active) return;
            if (!active) startupCapture = false;
            capturing = active; captureReady = false;
            if (active) { DismissPopups(); beforeMenu = menuOpen; beforeStats = statsVisible; menuOpen = false; document.rootVisualElement.focusController?.focusedElement?.Blur(); SetStats(false); Release(safe); }
            else { statsVisible = beforeStats; SetStats(beforeStats); }
            if (menuMotion.IsActive()) menuMotion.Cancel();
            Animate(safe, !active, ref captureMotion, () => { captureReady = active; DebugToolsSdk.Changed(); });
            if (!active) { if (menu != null) { menu.style.display = beforeMenu ? DisplayStyle.Flex : DisplayStyle.None; menu.style.opacity = 1; menu.SetEnabled(beforeMenu); menu.pickingMode = beforeMenu ? PickingMode.Position : PickingMode.Ignore; } menuOpen = beforeMenu; }
            DebugToolsSdk.Changed();
        }
        private void Update() {
            if (!initialized) return;
            if (Time.unscaledTime >= nextThemeCheck) { nextThemeCheck = Time.unscaledTime + .25f; RefreshTheme(); }
            if (lastSafe != Screen.safeArea || lastWidth != Screen.width || lastHeight != Screen.height || TouchScreenKeyboard.visible || keyboardVisible) RefreshGeometry();
            if (stats != null && stats.Sample(Time.unscaledDeltaTime, config.statsInterval, out var text)) { hud.text = text; RefreshGeometry(); }
            // A clean Marketing launch can only be restored by an explicit SDK call.
            if (startupCapture) return;
            if (Touchscreen.current != null) {
                var touch = Touchscreen.current.primaryTouch;
                Gesture(this, touch.press.wasPressedThisFrame, touch.press.wasReleasedThisFrame, touch.position.ReadValue());
            } else if (Mouse.current != null) Gesture(this, Mouse.current.leftButton.wasPressedThisFrame, Mouse.current.leftButton.wasReleasedThisFrame, Mouse.current.position.ReadValue());

            static void Gesture(DebugHost context, bool down, bool up, Vector2 position) {
                if (down) { context.tapOrigin = position; context.tapPressed = true; }
                if (!up || !context.tapPressed) return; context.tapPressed = false;
                var unitScale = context.document.rootVisualElement.resolvedStyle.width / Mathf.Max(1, Screen.width);
                if ((position - context.tapOrigin).magnitude * unitScale > 12 || position.x * unitScale > context.config.gestureSize || (Screen.height - position.y) * unitScale > context.config.gestureSize) { context.tapCount = 0; return; }
                var now = Time.unscaledTimeAsDouble;
                context.tapCount = now - context.lastTap <= context.config.gestureInterval ? context.tapCount + 1 : 1; context.lastTap = now;
                if (context.tapCount < context.config.gestureTaps) return;
                context.tapCount = 0;
                if (context.capturing) context.Capture(false); else { context.bubble.style.display = DisplayStyle.Flex; context.ShowMenu(true); }
            }
        }

        private void OnApplicationPause(bool paused) { if (paused) { if (initialized) DismissPopups(); tapPressed = false; tapCount = 0; Release(safe); stats?.Dispose(); stats = null; } else if (initialized) { SetStats(statsVisible); RefreshGeometry(); } }
        private void OnDestroy() { if (initialized && document != null) DismissPopups(); if (menuMotion.IsActive()) menuMotion.Cancel(); if (captureMotion.IsActive()) captureMotion.Cancel(); if (statsMotion.IsActive()) statsMotion.Cancel(); stats?.Dispose(); if (panel != null) Destroy(panel); if (DebugToolsSdk.host == this) { DebugToolsSdk.host = null; DebugLogs.Reset(); } }
    }
}