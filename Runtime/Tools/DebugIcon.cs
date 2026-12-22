using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    // A single 24-point drawing grid keeps the controls independent of font coverage.
    internal sealed class DebugIcon : VisualElement {
        internal enum Mark { Close, Pin, Pinned, Clear, Copy, Export, Game, Others, Log, Info, Capture, Recenter, Reset, Check, Eye, EyeOff, Collapse, Follow, Warning, Error }
        private Mark shape;
        private Mark geometryShape;
        private Color geometryColor;
        private VectorImage geometry;
        internal bool GeometryReady => geometry != null;
        internal int GeometryBuildCount { get; private set; }
        internal Mark Shape {
            get => shape;
            set { if (shape == value) return; shape = value; ReleaseGeometry(); MarkDirtyRepaint(); }
        }

        internal DebugIcon(Mark shape) {
            Shape = shape;
            pickingMode = PickingMode.Ignore;
            AddToClassList("debug-icon");
            generateVisualContent += Draw;
            RegisterCallback<DetachFromPanelEvent>(_ => ReleaseGeometry());
        }

        internal static Button Create(string name, Mark shape, string help, Action click, string caption = null) {
            var button = new Button(click) { name = name, tooltip = help, text = caption ?? string.Empty };
            button.AddToClassList(caption == null ? "debug-icon-button" : "debug-icon-label");
            button.Add(new DebugIcon(shape));
            return button;
        }

        internal static void SetPinned(Button button, bool pinned, string label) {
            button.tooltip = (pinned ? "Unpin " : "Pin ") + label;
            button.EnableInClassList("debug-pinned", pinned);
            var icon = button.Q<DebugIcon>();
            icon.Shape = pinned ? Mark.Pinned : Mark.Pin;
            icon.MarkDirtyRepaint();
        }

        // Tessellate the same public Painter2D paths during bounded startup layout
        // warmup. No command is invoked, focus moved, control enabled, or hidden panel
        // rendered. A first user Open still performs its real first visible render.
        internal void PrewarmGeometry() {
            var color = resolvedStyle.color;
            if (geometry != null && geometryShape == Shape && geometryColor == color) return;
            ReleaseGeometry();
            var image = ScriptableObject.CreateInstance<VectorImage>();
            image.name = "Debug icon " + Shape;
            image.hideFlags = HideFlags.HideAndDontSave;
            try {
                using var painter = new Painter2D();
                Paint(painter, color);
                if (!painter.SaveToVectorImage(image)) throw new InvalidOperationException("Debug icon vector preparation failed: " + Shape);
                geometry = image; geometryShape = Shape; geometryColor = color;
                ++GeometryBuildCount;
            } catch {
                UnityEngine.Object.Destroy(image);
                throw;
            }
        }
        private void ReleaseGeometry() {
            if (geometry != null) UnityEngine.Object.Destroy(geometry);
            geometry = null;
        }
        private void Draw(MeshGenerationContext context) {
            PrewarmGeometry();
             // SaveToVectorImage trims the path bounds. Center them in the original 24-point grid.
            var origin = new Vector2((24f - geometry.width) * .5f, (24f - geometry.height) * .5f);
            context.DrawVectorImage(geometry, origin, 0, Vector2.one);
        }
        private void Paint(Painter2D pen, Color color) {
            pen.strokeColor = pen.fillColor = color;
            pen.lineWidth = 2;
            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Round;
            pen.BeginPath();
            switch (Shape) {
                case Mark.Close:
                    Start(5, 5); To(19, 19); Start(19, 5); To(5, 19);
                    break;
                case Mark.Pin:
                case Mark.Pinned:
                    Start(7, 3); To(17, 3); To(16, 5); To(16, 10); To(19, 13); To(19, 15);
                    To(5, 15); To(5, 13); To(8, 10); To(8, 5); pen.ClosePath();
                    if (Shape == Mark.Pinned) pen.Fill();
                    Start(12, 15); To(12, 21);
                    break;
                case Mark.Collapse:
                    Start(4, 8); To(12, 4); To(20, 8); To(12, 12); pen.ClosePath();
                    Start(4, 12); To(12, 16); To(20, 12);
                    Start(4, 16); To(12, 20); To(20, 16);
                    break;
                case Mark.Follow:
                    Start(12, 4); To(12, 16); Start(6, 10); To(12, 16); To(18, 10);
                    Start(5, 20); To(19, 20);
                    break;
                case Mark.Warning:
                    Start(12, 3); To(22, 20); To(2, 20); pen.ClosePath();
                    Start(12, 9); To(12, 13); Start(12, 16); To(12, 16.2f);
                    break;
                case Mark.Error:
                    Ring(9); Start(9, 9); To(15, 15); Start(15, 9); To(9, 15);
                    break;
                case Mark.Clear:
                    Start(4, 6); To(20, 6); Start(9, 6); To(9, 3); To(15, 3); To(15, 6);
                    Start(6, 6); To(7, 21); To(17, 21); To(18, 6);
                    Start(10, 10); To(10, 17); Start(14, 10); To(14, 17);
                    break;
                case Mark.Copy:
                    Start(8, 8); To(20, 8); To(20, 21); To(8, 21); pen.ClosePath();
                    Start(4, 16); To(4, 3); To(15, 3); To(15, 4);
                    break;
                case Mark.Export:
                    Start(12, 15); To(12, 3); Start(7, 8); To(12, 3); To(17, 8);
                    Start(4, 14); To(4, 20); To(20, 20); To(20, 14);
                    break;
                case Mark.Game:
                    Start(8, 5); To(16, 5);
                    pen.BezierCurveTo(new Vector2(20, 5), new Vector2(21, 10), new Vector2(22, 16));
                    pen.BezierCurveTo(new Vector2(22, 20), new Vector2(19, 21), new Vector2(16, 16));
                    To(8, 16);
                    pen.BezierCurveTo(new Vector2(5, 21), new Vector2(2, 20), new Vector2(2, 16));
                    pen.BezierCurveTo(new Vector2(3, 10), new Vector2(4, 5), new Vector2(8, 5));
                    Start(6, 11); To(10, 11); Start(8, 9); To(8, 13);
                    Start(15, 12); To(15.5f, 12); Start(17, 9); To(17.5f, 9);
                    break;
                case Mark.Others:
                    for (int x = 4; x <= 14; x += 10) for (int y = 4; y <= 14; y += 10) {
                        Start(x, y); To(x + 6, y); To(x + 6, y + 6); To(x, y + 6); pen.ClosePath();
                    }
                    break;
                case Mark.Log:
                    Start(4, 3); To(20, 3); To(20, 21); To(4, 21); pen.ClosePath();
                    Start(8, 8); To(16, 8); Start(8, 12); To(16, 12); Start(8, 16); To(13, 16);
                    break;
                case Mark.Info:
                    Ring(9); Start(11, 11); To(12, 11); To(12, 16); Start(11, 16); To(14, 16);
                    Start(12, 7); To(12, 7.5f);
                    break;
                case Mark.Capture:
                    Start(3, 7); To(8, 7); To(10, 4); To(14, 4); To(16, 7); To(21, 7);
                    To(21, 20); To(3, 20); pen.ClosePath();
                    Start(16, 13); pen.Arc(new Vector2(12, 13), 4, 0, 360);
                    break;
                case Mark.Recenter:
                    Ring(7); Start(12, 2); To(12, 6); Start(12, 18); To(12, 22);
                    Start(2, 12); To(6, 12); Start(18, 12); To(22, 12); Ring(2);
                    break;
                case Mark.Reset:
                    Start(4, 4); To(4, 10); To(10, 10);
                    Start(4, 10); pen.BezierCurveTo(new Vector2(7, -1), new Vector2(21, 2), new Vector2(21, 12));
                    pen.BezierCurveTo(new Vector2(21, 22), new Vector2(8, 24), new Vector2(4, 16));
                    break;
                case Mark.Check:
                    Start(4, 12); To(10, 18); To(20, 6);
                    break;
                case Mark.Eye:
                case Mark.EyeOff:
                    Start(3, 12); pen.BezierCurveTo(new Vector2(7, 4), new Vector2(17, 4), new Vector2(21, 12));
                    pen.BezierCurveTo(new Vector2(17, 20), new Vector2(7, 20), new Vector2(3, 12));
                    if (Shape is Mark.Eye) Ring(3); else { Start(5, 5); To(19, 19); }
                    break;
            }
            pen.Stroke();

            void Start(float x, float y) => pen.MoveTo(new Vector2(x, y));
            void To(float x, float y) => pen.LineTo(new Vector2(x, y));
            void Ring(int radius) {
                Start(12 + radius, 12);
                pen.Arc(new Vector2(12, 12), radius, 0, 360);
            }
        }
    }
}