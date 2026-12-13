using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    // A single 24-point drawing grid keeps the controls independent of font coverage.
    internal sealed class DebugIcon : VisualElement {
        internal enum Mark { Close, Pin, Pinned, Clear, Copy, Export, Terminal, Info, Capture, Recenter, Reset, Check, Left, Right }
        internal Mark Shape { get; private set; }

        internal DebugIcon(Mark shape) {
            Shape = shape;
            pickingMode = PickingMode.Ignore;
            AddToClassList("debug-icon");
            generateVisualContent += Draw;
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

        private void Draw(MeshGenerationContext context) {
            var pen = context.painter2D;
            pen.strokeColor = pen.fillColor = resolvedStyle.color;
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
                case Mark.Terminal:
                    Start(4, 6); To(10, 12); To(4, 18); Start(13, 18); To(20, 18);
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
                case Mark.Left:
                    Start(15, 6); To(9, 12); To(15, 18);
                    break;
                case Mark.Right:
                    Start(9, 6); To(15, 12); To(9, 18);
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