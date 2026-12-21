using System;
using System.Collections;
using System.Linq;
using LitMotion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    [DefaultExecutionOrder(-32000)]
    internal sealed class DebugHost : MonoBehaviour {
        [SerializeField] internal DebugToolsConfig config;
        internal const float BubbleSize = 34;
        // The outer border is the hit boundary, including its rounded corners.
        private sealed class DebugTrigger : Button {
            public override bool ContainsPoint(Vector2 point) {
                if (!base.ContainsPoint(point)) return false;
                var box = new Rect(Vector2.zero, layout.size);
                float radius = Mathf.Min(resolvedStyle.borderTopLeftRadius, Mathf.Min(box.width, box.height) * .5f);
                if (!(radius > 0)) return true;
                var closest = new Vector2(Mathf.Clamp(point.x, box.xMin + radius, box.xMax - radius),
                    Mathf.Clamp(point.y, box.yMin + radius, box.yMax - radius));
                return (point - closest).sqrMagnitude <= radius * radius;
            }
        }
        private UIDocument document;
        private PanelSettings panel;
        private VisualElement safe, bubble, visibilityRail;
        private DebugMenu.Sheet menu;
        private int unobscuredHeight;
        private Rect lastKeyboard;
        private InputAction dismiss;
        private bool dismissPending;
        private Vector2 safeSize;
        private Button visibilityToggle;
        private Label hud;
        private DebugStats stats;
        private bool initialized, menuOpen, capturing, captureReady, statsVisible, beforeMenu, beforeStats;
        private MotionHandle menuMotion, captureMotion, statsMotion;
        private Coroutine menuLayoutWarmup;
        internal bool MenuLayoutWarmupPending => menuLayoutWarmup != null;
        private Vector2 bubblePosition, pressPosition, pointerStart;
        private int dragPointer = -1, tapCount;
        private bool dragged, tapPressed, keyboardVisible;
        private bool startupCapture;
        private bool bubbleVisible = true;
        private bool globalHidden;
        private double lastTap;
        private Vector2 tapOrigin;
        private Rect lastSafe;
        private int lastWidth, lastHeight;
        private float nextThemeCheck;
        internal bool IsOpen => menuOpen;
        internal bool IsCapturing => capturing;
        internal bool CaptureReady => captureReady;
        internal bool StatsVisible => statsVisible;
        internal bool BubbleVisible => bubbleVisible;
        internal bool UiHidden => globalHidden;
        internal bool MenuReady => menu != null;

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
            var trigger = new DebugTrigger { name = "debug-bubble", tooltip = "Debug tools - Drag to move" };
            // Clickable delivers the original event for both pointer release and navigation.
            trigger.clickable.clickedWithEventInfo += evt => {
                if (!globalHidden && !capturing && (evt is NavigationSubmitEvent ? dragPointer < 0 : !dragged)) ShowMenu(!menuOpen);
            };
            bubble = trigger;
            bubble.AddToClassList("debug-trigger"); bubble.AddToClassList("debug-bubble"); safe.Add(bubble);
            var icon = new VisualElement { name = "debug-bubble-icon", pickingMode = PickingMode.Ignore };
            icon.AddToClassList("debug-bug");
            icon.generateVisualContent += DrawBug;
            bubble.Add(icon);
            visibilityRail = new VisualElement { name = "debug-visibility-rail", pickingMode = PickingMode.Ignore };
            visibilityRail.style.position = Position.Absolute;
            visibilityToggle = new DebugTrigger { name = "debug-visibility-toggle", tooltip = "Hide UI" };
            visibilityToggle.clicked += () => SetGlobalVisibility(globalHidden);
            visibilityToggle.AddToClassList("debug-trigger");
            visibilityToggle.Add(new DebugIcon(DebugIcon.Mark.Eye));
            visibilityToggle.AddToClassList("debug-visibility-toggle"); visibilityRail.Add(visibilityToggle); safe.Add(visibilityRail);
            visibilityRail.style.width = BubbleSize; visibilityRail.style.height = BubbleSize;
            hud = new Label { name = "debug-stats", pickingMode = PickingMode.Ignore }; hud.AddToClassList("debug-stats"); SetStatsText(hud, string.Empty); safe.Add(hud);
            hud.style.display = DisplayStyle.None; hud.style.opacity = 0;
            statsVisible = DebugSdk.BuildType is DebugBuildType.Tester && DebugSdk.IsEnabled(DebugFeature.Performance);
            bubbleVisible = true;
            // Observe the press before Button consumes it with StopImmediatePropagation.
            bubble.RegisterCallback<PointerDownEvent>(e => {
                if (globalHidden || capturing || dragPointer >= 0 || e.button != 0) return;
                dragPointer = e.pointerId; dragged = false; pressPosition = e.position; pointerStart = bubblePosition; bubble.CapturePointer(e.pointerId);
            }, TrickleDown.TrickleDown);
            void TrackBubble(Vector2 position) {
                var delta = position - pressPosition;
                if (delta.sqrMagnitude > 36) dragged = true;
                if (!dragged) return;
                bubblePosition = ClampBubble(this, pointerStart + delta); PositionBubble();
            }
            void CancelBubble(int pointerId) {
                if (pointerId != dragPointer) return;
                dragPointer = -1;
                // A cancelled drag never commits a new position or activates the menu.
                dragged = true;
                RefreshGeometry();
            }
            bubble.RegisterCallback<PointerMoveEvent>(e => {
                if (e.pointerId == dragPointer) TrackBubble(e.position);
            }, TrickleDown.TrickleDown);
            // Commit before Clickable releases capture and invokes the button. A fast touch
            // can end at a new position without a separate move event.
            bubble.RegisterCallback<PointerUpEvent>(e => {
                if (e.pointerId != dragPointer) return;
                TrackBubble(e.position);
                dragPointer = -1;
                bubble.ReleasePointer(e.pointerId);
                if (dragged) {
                    var span = BubbleSpan;
                    DebugPrefs.Write(DebugPrefs.Key("bubble-x"), span.x > 0 ? bubblePosition.x / span.x : 0);
                    DebugPrefs.Write(DebugPrefs.Key("bubble-y"), span.y > 0 ? bubblePosition.y / span.y : 0);
                    DebugPrefs.Write(DebugPrefs.Key("bubble-dragged"), true);
                }
            }, TrickleDown.TrickleDown);
            bubble.RegisterCallback<PointerCancelEvent>(e => CancelBubble(e.pointerId), TrickleDown.TrickleDown);
            bubble.RegisterCallback<PointerCaptureOutEvent>(e => CancelBubble(e.pointerId), TrickleDown.TrickleDown);
            // Target textures can have a different aspect ratio from Screen. Recompute once
            // their runtime panel layout changes, without changing GameView or Screen state.
            root.RegisterCallback<GeometryChangedEvent>(evt => {
                if (evt.newRect.size != evt.oldRect.size) RefreshGeometry();
            });
            hud.RegisterCallback<GeometryChangedEvent>(evt => {
                if (evt.newRect.size != evt.oldRect.size) PositionStats(hud, config.statsAnchor, config.statsOffset, safeSize);
            });
            RefreshGeometry(); SetStats(statsVisible); SetBubbleVisible(bubbleVisible);

            static Vector2 ClampBubble(DebugHost context, Vector2 position) {
                var span = context.BubbleSpan;
                return new(Mathf.Clamp(position.x, 0, span.x), Mathf.Clamp(position.y, 0, span.y));
            }
        }
        private static void DrawBug(MeshGenerationContext context) {
            var pen = context.painter2D;
            pen.strokeColor = context.visualElement.resolvedStyle.color;
            pen.lineWidth = 1.7f;
            pen.lineJoin = LineJoin.Round;
            pen.lineCap = LineCap.Round;
            pen.BeginPath();
            pen.MoveTo(new(6.5f, 6.5f));
            pen.BezierCurveTo(new(6.5f, 2.7f), new(13.5f, 2.7f), new(13.5f, 6.5f));
            pen.MoveTo(new(5, 7)); pen.LineTo(new(15, 7)); pen.LineTo(new(15, 12));
            pen.BezierCurveTo(new(15, 19.2f), new(5, 19.2f), new(5, 12));
            pen.ClosePath();
            Line(10, 10, 10, 16.5f);
            Line(7.7f, 4.3f, 6, 2.5f); Line(12.3f, 4.3f, 14, 2.5f);
            Line(5, 8, 2.5f, 6.5f); Line(15, 8, 17.5f, 6.5f);
            Line(5, 11.5f, 1.5f, 11.5f); Line(15, 11.5f, 18.5f, 11.5f);
            Line(5.6f, 14.5f, 2.5f, 16.5f); Line(14.4f, 14.5f, 17.5f, 16.5f);
            pen.Stroke();
            void Line(float x, float y, float u, float v) {
                pen.MoveTo(new(x, y)); pen.LineTo(new(u, v));
            }
        }
        private float BubbleStackHeight => config.showVisibilityToggle ? BubbleSize * 2 + 4 : BubbleSize;
        private Vector2 BubbleSpan => new(Mathf.Max(0, safe.resolvedStyle.width - BubbleSize), Mathf.Max(0, safe.resolvedStyle.height - BubbleStackHeight));
        internal static Vector2 Anchor(DebugAnchor anchor, Vector2 size, Vector2 item, Vector2 offset) {
            var column = (int)anchor % 3; var row = (int)anchor / 3;
            var span = Vector2.Max(Vector2.zero, size - item);
            return new Vector2(column is 0 ? offset.x : column is 1 ? span.x / 2 : span.x - offset.x, row is 0 ? offset.y : row is 1 ? span.y / 2 : span.y - offset.y);
        }
        private void PositionBubble() { bubble.style.left = bubblePosition.x; bubble.style.top = bubblePosition.y; if (visibilityRail != null) { visibilityRail.style.left = bubblePosition.x; visibilityRail.style.top = bubblePosition.y + BubbleSize + 4; } }
        internal static float KeyboardOverlap(Rect safeArea, int screenWidth, int screenHeight, int fullHeight, Rect keyboard) {
            // Android can resize the player surface, report a bottom inset, or both.
            // Subtract only the portion still covering this safe rect. A floating
            // keyboard must not collapse an entire panel to its top edge.
            if (!float.IsFinite(keyboard.height) || keyboard.height <= 0 ||
                (keyboard.width > 0 && keyboard.width < screenWidth * .75f)) return 0;
            var removed = Mathf.Max(0, fullHeight - screenHeight);
            return Mathf.Clamp(keyboard.height - removed - safeArea.yMin, 0, safeArea.height);
        }
        private void RefreshGeometry() {
            if (!initialized || document.rootVisualElement.panel == null) return;
            var target = panel.targetTexture;
            bool offscreen = target != null;
            var width = offscreen ? target.width : Screen.width;
            var height = offscreen ? target.height : Screen.height;
            var scale = document.rootVisualElement.resolvedStyle.width / Mathf.Max(1, width);
            if (!float.IsFinite(scale) || scale <= 0) scale = 1;
            // A texture has no device cutout or on-screen keyboard. Keep the native screen
            // safe-area/keyboard path intact for the actual device panel.
            var area = offscreen ? new Rect(0, 0, width, height) : Screen.safeArea;
            safe.style.left = area.xMin * scale; safe.style.right = (width - area.xMax) * scale;
            safe.style.top = (height - area.yMax) * scale; safe.style.bottom = area.yMin * scale;
            var size = safeSize = area.size * scale;
            var visible = !offscreen && TouchScreenKeyboard.visible;
            var keyboard = visible ? TouchScreenKeyboard.area : Rect.zero;
            if (!visible || width != lastWidth || unobscuredHeight <= 0) unobscuredHeight = height;
            var overlap = visible ? KeyboardOverlap(area, width, height, unobscuredHeight, keyboard) * scale : 0;
            // Reserve room only inside the open sheet. The HUD and trigger are overlays.
            menu?.SetKeyboard(visible, Mathf.Min(overlap, Mathf.Max(0, size.y - 124)));
            lastKeyboard = keyboard;
            var span = Vector2.Max(Vector2.zero, size - new Vector2(BubbleSize, BubbleStackHeight));
            if (dragPointer < 0) bubblePosition = DebugPrefs.Read(DebugPrefs.Key("bubble-dragged"), false) ? Vector2.Scale(span, new Vector2(DebugPrefs.Read(DebugPrefs.Key("bubble-x"), 0f), DebugPrefs.Read(DebugPrefs.Key("bubble-y"), 0f))) : Anchor(config.bubbleAnchor, size, new Vector2(BubbleSize, BubbleStackHeight), config.bubbleOffset);
            bubblePosition = new(Mathf.Clamp(bubblePosition.x, 0, span.x), Mathf.Clamp(bubblePosition.y, 0, span.y)); PositionBubble();
            PositionStats(hud, config.statsAnchor, config.statsOffset, size);
            lastSafe = Screen.safeArea; lastWidth = Screen.width; lastHeight = Screen.height;
            keyboardVisible = visible;
        }
        internal static void PositionStats(Label label, DebugAnchor anchor, Vector2 offset, Vector2 size) {
            // Constrain the actual edge, not the width of the previous sample.
            var extent = label.layout.size;
            if (!float.IsFinite(extent.x)) extent.x = 0;
            if (!float.IsFinite(extent.y)) extent.y = 0;
            var span = Vector2.Max(Vector2.zero, size - extent);
            var position = Anchor(anchor, size, extent, offset);
            bool right = (int)anchor % 3 == 2, bottom = (int)anchor / 3 == 2;
            label.style.left = right ? new StyleLength(StyleKeyword.Auto) : Mathf.Clamp(position.x, 0, span.x);
            label.style.right = right ? Mathf.Clamp(offset.x, 0, span.x) : new StyleLength(StyleKeyword.Auto);
            label.style.top = bottom ? new StyleLength(StyleKeyword.Auto) : Mathf.Clamp(position.y, 0, span.y);
            label.style.bottom = bottom ? Mathf.Clamp(offset.y, 0, span.y) : new StyleLength(StyleKeyword.Auto);
        }
        internal void ResetPosition() { DebugPrefs.Write(DebugPrefs.Key("bubble-dragged"), false); RefreshGeometry(); }
        internal void SetGlobalVisibility(bool visible) {
            if (globalHidden == !visible) return;
            globalHidden = !visible;
            tapPressed = false; tapCount = 0; dragPointer = -1; dragged = true;
            if (!visible) menu?.FinishEditing();
            Release(safe); DismissPopups();
            RefreshVisibility();
            DebugToolsSdk.VisibilityChanged(visible); DebugToolsSdk.Changed();
        }
        internal void SetBubbleVisible(bool visible) { bubbleVisible = visible; RefreshVisibility(); }
        private void RefreshVisibility() {
            if (menuMotion.IsActive()) menuMotion.Cancel();
            if (captureMotion.IsActive()) { captureMotion.Cancel(); captureReady = capturing; }
            if (statsMotion.IsActive()) statsMotion.Cancel();
            bool surface = !capturing;
            safe.style.display = surface ? DisplayStyle.Flex : DisplayStyle.None;
            safe.style.opacity = surface ? 1 : 0; safe.SetEnabled(surface); safe.pickingMode = PickingMode.Ignore;
            bool bubbleOn = bubbleVisible && !menuOpen && !capturing && !globalHidden;
            bubble.style.visibility = bubbleOn ? Visibility.Visible : Visibility.Hidden;
            bubble.pickingMode = bubbleOn && !globalHidden ? PickingMode.Position : PickingMode.Ignore;
            bubble.SetEnabled(bubbleOn && !globalHidden);
            bool menuOn = menuOpen && !capturing && !globalHidden;
            if (menu != null) {
                menu.style.display = menuOn ? DisplayStyle.Flex : DisplayStyle.None; menu.style.opacity = menuOn ? 1 : 0;
                menu.SetEnabled(menuOn && !globalHidden); menu.pickingMode = menuOn && !globalHidden ? PickingMode.Position : PickingMode.Ignore;
            }
            RefreshStats();
            bool toggleOn = config.showVisibilityToggle && surface && !startupCapture && (!menuOpen || globalHidden);
            visibilityRail.style.display = toggleOn ? DisplayStyle.Flex : DisplayStyle.None;
            visibilityRail.pickingMode = PickingMode.Ignore; visibilityRail.SetEnabled(toggleOn);
            visibilityToggle.pickingMode = toggleOn ? PickingMode.Position : PickingMode.Ignore; visibilityToggle.SetEnabled(toggleOn);
            visibilityToggle.style.opacity = globalHidden ? 0 : 1;
            visibilityToggle.tooltip = globalHidden ? "Show UI" : "Hide UI";
            visibilityToggle.Q<DebugIcon>().Shape = globalHidden ? DebugIcon.Mark.EyeOff : DebugIcon.Mark.Eye;
            visibilityToggle.Q<DebugIcon>().MarkDirtyRepaint();
        }
        private void Start() { if (!startupCapture) PrewarmMenu(); }
        internal void PrewarmMenu() {
            if (menu != null) return;
            menu = DebugMenu.Render(config.layout, false);
            menu.ResetPreferences = ResetMenu;
            if (dismiss == null) {
                // A short Android Back press can arrive entirely between two Update calls.
                // Listen to all keyboards, including a newly connected virtual keyboard.
                dismiss = new InputAction("Dismiss Debug", InputActionType.Button, "<Keyboard>/escape");
                dismiss.performed += _ => {
                    if (menuOpen && !keyboardVisible && !TouchScreenKeyboard.visible && !globalHidden &&
                        document.rootVisualElement.panel?.visualTree.Q<ScrollView>(className: GenericDropdownMenu.containerInnerUssClassName) == null)
                        dismissPending = true;
                };
                dismiss.Enable();
            }
            if (menu.Q<Button>("debug-capture") is { } capture) {
                var instruction = new Label($"To restore Debug, tap the top-left corner {config.gestureTaps} times.");
                instruction.AddToClassList("debug-value");
                capture.parent.Insert(capture.parent.IndexOf(capture) + 1, instruction);
            }
            // A display:none tree never gets its first panel layout/text measurement.
            // Resolve that work once, invisibly and disabled, before the first open.
            menu.style.visibility = Visibility.Hidden;
            menu.style.display = DisplayStyle.Flex; menu.style.opacity = 0;
            menu.pickingMode = PickingMode.Ignore; menu.SetEnabled(false);
            safe.Add(menu);
            RefreshGeometry();
            menuLayoutWarmup = StartCoroutine(WarmMenuLayout(menu));
        }
        private IEnumerator WarmMenuLayout(VisualElement cached) {
            // Geometry callbacks can change the narrow/short classes after the first
            // layout. Wait for two consecutive measured sizes, with a hard bound for
            // unattached/hidden panels. This coroutine adds no recurring scheduler or
            // hidden render pass. The attached menu separately retains each cell's
            // 250 ms availability refresh; Render(false) also calls custom factories.
            Vector2 previous = default;
            for (var frame = 0; frame < 8; ++frame) {
                yield return null;
                var size = cached.layout.size;
                bool measured = cached.panel != null && float.IsFinite(size.x) && float.IsFinite(size.y)
                    && size.x > 0 && size.y > 0;
                if (measured && size == previous) break;
                previous = measured ? size : default;
            }
            menuLayoutWarmup = null;
            if (menu != cached || menuOpen) yield break;
            // Hidden layout does not invoke generateVisualContent. Prepare retained
            // icon vectors now, without showing/enabling controls or moving focus.
            if (cached.panel != null && cached.layout.width > 0 && cached.layout.height > 0)
                foreach (var icon in cached.Query<DebugIcon>().ToList()) icon.PrewarmGeometry();
            cached.style.display = DisplayStyle.None;
            cached.style.visibility = StyleKeyword.Null;
        }
        private void FinishMenuLayoutWarmup() {
            if (menuLayoutWarmup != null) { StopCoroutine(menuLayoutWarmup); menuLayoutWarmup = null; }
            if (menu != null) menu.style.visibility = StyleKeyword.Null;
        }
        private void ResetMenu() {
            // Pins, form values and foldouts belong to the retained tree.
            // Recreate it so old closures cannot write deleted preferences back.
            FinishMenuLayoutWarmup();
            menu.FinishEditing();
            if (menuMotion.IsActive()) menuMotion.Cancel();
            menu.RemoveFromHierarchy();
            menu = null;
            PrewarmMenu();
            FinishMenuLayoutWarmup();
            RefreshVisibility();
        }
        internal void ShowMenu(bool open) {
            if (globalHidden) return;
            if (capturing && open) Capture(false);
            if (menuOpen == open) return;
            if (!open) { menu?.FinishEditing(); DismissPopups(); }
            dismissPending = false;
            menuOpen = open;
            if (open) { PrewarmMenu(); FinishMenuLayoutWarmup(); }
            // The trigger may straddle any edge of the menu after a drag.
            // Keep its layout, but remove it from rendering and picking through the entire fade.
            if (open) {
                bubble.style.visibility = Visibility.Hidden;
                visibilityRail.style.display = DisplayStyle.None;
            }
            Animate(menu, open, ref menuMotion, () => {
                if (!menuOpen && !capturing && config.showVisibilityToggle && !startupCapture) {
                    visibilityRail.style.display = DisplayStyle.Flex;
                    visibilityRail.SetEnabled(true);
                    visibilityToggle.SetEnabled(true);
                    visibilityToggle.pickingMode = PickingMode.Position;
                }
                if (!globalHidden && !menuOpen && !capturing && bubbleVisible) { bubble.style.visibility = Visibility.Visible; bubble.pickingMode = PickingMode.Position; bubble.SetEnabled(true); }
            });
            DebugToolsSdk.Changed();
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
        internal static void SetStatsText(Label label, string text) {
            // Keep the padded HUD invisible until a complete sample exists.
            label.text = text;
            if (string.IsNullOrEmpty(text)) label.style.visibility = Visibility.Hidden;
            else label.style.visibility = StyleKeyword.Null;
        }
        internal void SetStats(bool visible) {
            statsVisible = visible && DebugSdk.IsEnabled(DebugFeature.Performance);
            menu?.StatsToggle?.SetValueWithoutNotify(statsVisible);
            if (statsMotion.IsActive()) statsMotion.Cancel();
            RefreshStats();
        }
        private void RefreshStats() {
            bool statsOn = statsVisible && !capturing && !globalHidden;
            hud.style.display = statsOn ? DisplayStyle.Flex : DisplayStyle.None; hud.style.opacity = statsOn ? 1 : 0;
            hud.SetEnabled(false); hud.pickingMode = PickingMode.Ignore;
            if (!statsOn) { stats?.Dispose(); stats = null; } else stats ??= new DebugStats();
        }
        internal void Capture(bool active) {
            if (capturing == active) return;
            if (!active) startupCapture = false;
            capturing = active; captureReady = false;
            if (active) { menu?.FinishEditing(); DismissPopups(); beforeMenu = menuOpen; beforeStats = statsVisible; menuOpen = false; document.rootVisualElement.focusController?.focusedElement?.Blur(); SetStats(false); Release(safe); }
            else { statsVisible = beforeStats; SetStats(beforeStats); }
            if (menuMotion.IsActive()) menuMotion.Cancel();
            Animate(safe, !active, ref captureMotion, () => { captureReady = active; DebugToolsSdk.Changed(); });
            if (!active) {
                if (menu != null) { menu.style.display = beforeMenu ? DisplayStyle.Flex : DisplayStyle.None; menu.style.opacity = 1; menu.SetEnabled(beforeMenu); menu.pickingMode = beforeMenu ? PickingMode.Position : PickingMode.Ignore; }
                menuOpen = beforeMenu;
                RefreshVisibility();
            }
            DebugToolsSdk.Changed();
        }
        private void Update() {
            if (!initialized) return;
            if (Time.unscaledTime >= nextThemeCheck) { nextThemeCheck = Time.unscaledTime + .25f; RefreshTheme(); }
            bool visible = panel.targetTexture == null && TouchScreenKeyboard.visible;
            if (lastSafe != Screen.safeArea || lastWidth != Screen.width || lastHeight != Screen.height ||
                visible != keyboardVisible || (visible && lastKeyboard != TouchScreenKeyboard.area)) RefreshGeometry();
            if (stats != null && stats.Sample(Time.unscaledDeltaTime, config.statsInterval, out var text)) SetStatsText(hud, text);
            // A clean Marketing launch can only be restored by an explicit SDK call.
            bool closeRequested = dismissPending;
            dismissPending = false;
            if (startupCapture || globalHidden) return;
            if (menuOpen && !visible && closeRequested) {
                ShowMenu(false);
                return;
            }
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
                if (context.capturing) context.Capture(false);
                else context.ShowMenu(true);
            }
        }

        private void OnApplicationPause(bool paused) { if (paused) { if (initialized) DismissPopups(); tapPressed = false; tapCount = 0; Release(safe); stats?.Dispose(); stats = null; } else if (initialized) { SetStats(statsVisible); RefreshGeometry(); } }
        private void OnDestroy() {
            dismiss?.Dispose();
            FinishMenuLayoutWarmup();
            if (globalHidden) {
                globalHidden = false;
                try { DebugToolsSdk.VisibilityChanged(true); }
                catch (Exception error) { UnityEngine.Debug.LogException(error); }
            }
            if (initialized && document != null) DismissPopups();
            if (menuMotion.IsActive()) menuMotion.Cancel();
            if (captureMotion.IsActive()) captureMotion.Cancel();
            if (statsMotion.IsActive()) statsMotion.Cancel();
            stats?.Dispose(); if (panel != null) Destroy(panel);
            if (DebugToolsSdk.host == this) { DebugToolsSdk.host = null; DebugLogs.Reset(); }
        }
    }
}