using System;
using UnityEngine;

namespace RiseOn.Debug.Tests {
    // Test-only pixel oracle. Input rows use Texture2D.GetPixels32's bottom-up order.
    // The clear reference is acquired with the entire Debug root absent, never from
    // the candidate hidden frame. A second, reversed clear proves the panel updated.
    internal static class DebugPixelValidation {
        internal const int ChannelTolerance = 2;

        private static string Shape(Color32[] pixels, int width, int height) {
            if (width <= 0 || height <= 0 || pixels == null || (long)width * height != pixels.LongLength)
                return "Invalid image dimensions or pixel count.";
            return null;
        }
        private static int Delta(Color32 a, Color32 b) => Math.Max(Math.Max(Math.Abs(a.r - b.r), Math.Abs(a.g - b.g)),
            Math.Max(Math.Abs(a.b - b.b), Math.Abs(a.a - b.a)));
        private static bool Uniform(Color32[] pixels) {
            for (int i = 1; i < pixels.Length; ++i)
                if (Delta(pixels[i], pixels[0]) > ChannelTolerance) return false;
            return true;
        }
        private static byte Encode(double linear, bool srgb) => (byte)Math.Round(255 * (srgb
            ? (linear <= .0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - .055)
            : linear), MidpointRounding.AwayFromZero);
        private static Color32 Clear(bool reversed, bool srgb) => new Color32(Encode(reversed ? .5 : .3, srgb),
            Encode(.4, srgb), Encode(reversed ? .3 : .5, srgb), 255);

        internal static string ClearReference(Color32[] reference, Color32[] challenge, int width, int height) {
            var shape = Shape(reference, width, height) ?? Shape(challenge, width, height);
            if (shape != null) return shape;
            // Allow only the declared .3/.4/.5 clear, either direct UNorm or with
            // the standard linear-to-sRGB transfer, consistently for BOTH captures.
            bool known = false;
            foreach (var srgb in new[] { false, true })
                if (Delta(reference[0], Clear(false, srgb)) <= ChannelTolerance
                    && Delta(challenge[0], Clear(true, srgb)) <= ChannelTolerance) known = true;
            if (!known) return "Reference/challenge do not match the independently declared clear colors and transfer.";
            if (!Uniform(reference) || !Uniform(challenge)) return "Debug-free reference/challenge contains rendered content.";
            return null;
        }
        internal static string Hidden(Color32[] pixels, Color32[] reference, int width, int height) {
            var shape = Shape(pixels, width, height) ?? Shape(reference, width, height);
            if (shape != null) return shape;
            int different = 0, maximum = 0;
            for (int i = 0; i < pixels.Length; ++i) {
                int delta = Delta(pixels[i], reference[i]);
                maximum = Math.Max(maximum, delta);
                if (delta > ChannelTolerance) ++different;
            }
            return different == 0 ? null : $"Hidden frame differs from known-clear reference: {different} pixels, maximum RGBA delta {maximum}.";
        }
        internal static string Visible(Color32[] pixels, Color32[] reference, int width, int height) {
            var shape = Shape(pixels, width, height) ?? Shape(reference, width, height);
            if (shape != null) return shape;
            if (Uniform(pixels)) return "Reject a uniform visible panel capture.";
            bool content = false;
            for (int i = 0; i < pixels.Length; ++i) {
                if (pixels[i].a < 255 - ChannelTolerance) return "Reject transparent pixels in an opaque-clear panel.";
                if (Delta(pixels[i], reference[i]) > ChannelTolerance) content = true;
            }
            return content ? null : "Reject a clear-only visible panel capture.";
        }
        // Compatibility for existing callers whose clear contract is the original declared .3/.4/.5.
        // New backdrops must use the explicit alpha/transfer overload; never infer alpha from candidate pixels.
        internal static string Hud(Color32[] pixels, Color32[] reference, int width, int height, int x0, int y0, int x1, int y1) {
            var shape = Shape(reference, width, height);
            if (shape != null) return shape;
            foreach (var srgb in new[] { false, true })
                if (Delta(reference[0], Clear(false, srgb)) <= ChannelTolerance)
                    return Hud(pixels, reference, width, height, x0, y0, x1, y1, .24, srgb);
            return "Unknown reference transfer; provide the declared background alpha and sRGB transfer explicitly.";
        }
        private static double Decode(byte encoded, bool srgb) {
            double value = encoded / 255.0;
            return !srgb ? value : value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
        }
        private static Color32 Composite(Color32 clear, double alpha, bool srgb) => new Color32(
            Encode(Decode(clear.r, srgb) * (1 - alpha), srgb),
            Encode(Decode(clear.g, srgb) * (1 - alpha), srgb),
            Encode(Decode(clear.b, srgb) * (1 - alpha), srgb), 255);
        private static bool InBounds(int width, int height, int x0, int y0, int x1, int y1) =>
            x0 >= 0 && y0 >= 0 && x1 <= width && y1 <= height && x0 < x1 && y1 - y0 >= 2;

        // Black background and white face are the declared .debug-stats contract. The transfer
        // comes from panel targetTexture.sRGB && activeColorSpace == Linear, not the screenshot.
        internal static string Hud(Color32[] pixels, Color32[] reference, int width, int height,
            int x0, int y0, int x1, int y1, double backgroundAlpha, bool srgb) {
            var visible = Visible(pixels, reference, width, height);
            if (visible != null) return visible;
            if (!InBounds(width, height, x0, y0, x1, y1)) return "Invalid or clipped expected HUD bounds.";
            if (!(backgroundAlpha > 0 && backgroundAlpha < 1) || double.IsNaN(backgroundAlpha))
                return "Expected background alpha must be explicitly translucent.";
            int count = 0, compositedBackground = 0, distinguishableBackground = 0, solidWhite = 0, darkEdges = 0;
            int[] ink = new int[2], fill = new int[2], whiteCore = new int[2];
            for (int y = y0; y < y1; ++y) for (int x = x0; x < x1; ++x) {
                int index = (height - 1 - y) * width + x;
                var p = pixels[index]; var clear = reference[index];
                if (clear.a < 255 - ChannelTolerance) return "Reference must be opaque before compositing.";
                var expected = Composite(clear, backgroundAlpha, srgb);
                ++count;
                bool observable = Delta(expected, clear) > ChannelTolerance;
                if (observable) ++distinguishableBackground;
                if (observable && Delta(p, expected) <= ChannelTolerance) ++compositedBackground;
                bool white = p.r >= 250 && p.g >= 250 && p.b >= 250;
                if (white) ++solidWhite;
                // Compare against the expected panel, not absolute darkness: a dark backdrop
                // is not evidence of a text outline. Antialiased rounded corners need not match.
                int edge = Math.Min(expected.r, Math.Min(expected.g, expected.b)) - Math.Max(p.r, Math.Max(p.g, p.b));
                double panelLuminance = .2126 * Decode(expected.r, srgb) + .7152 * Decode(expected.g, srgb) + .0722 * Decode(expected.b, srgb);
                double edgeLuminance = .2126 * Decode(p.r, srgb) + .7152 * Decode(p.g, srgb) + .0722 * Decode(p.b, srgb);
                if (edge >= 10 && (panelLuminance + .05) / (edgeLuminance + .05) >= 1.25) ++darkEdges;
                int line = 2 * (y - y0) / (y1 - y0);
                if (Delta(p, expected) >= 32) ++ink[line];
                if (p.r >= 215 && p.g >= 215 && p.b >= 215
                    && Math.Min(p.r, Math.Min(p.g, p.b)) - Math.Max(expected.r, Math.Max(expected.g, expected.b)) >= 8) ++fill[line];
                if (white) ++whiteCore[line];
            }
            if ((double)solidWhite / count >= .6) return "Reject blank white HUD rectangle.";
            if ((double)distinguishableBackground / count <= .25)
                return "Declared backdrop cannot distinguish expected translucent panel from missing panel.";
            if ((double)compositedBackground / count <= .25)
                return "HUD background does not match declared alpha composition over independent reference.";
            if (darkEdges <= 8) return "Outline/shadow glyph contrast must survive capture.";
            for (int line = 0; line < 2; ++line) {
                if (ink[line] <= 8) return "Expected visible stats line " + line;
                if (whiteCore[line] <= 8) return "Missing opaque white glyph cores on stats line " + line;
                if ((double)fill[line] / ink[line] <= .1) return "Missing readable white face on stats line " + line;
            }
            return null;
        }

        // Run with the SAME target, geometry and text; only textShadow is cleared for the
        // challenge. This proves shadow separately and requires outline in the no-shadow image.
        internal static string HudDecorations(Color32[] normal, Color32[] noShadow, Color32[] reference,
            int width, int height, int x0, int y0, int x1, int y1, double backgroundAlpha, bool srgb) {
            var error = Hud(normal, reference, width, height, x0, y0, x1, y1, backgroundAlpha, srgb)
                ?? Hud(noShadow, reference, width, height, x0, y0, x1, y1, backgroundAlpha, srgb);
            if (error != null) return error;
            int darker = 0, lighter = 0;
            for (int y = y0; y < y1; ++y) for (int x = x0; x < x1; ++x) {
                int i = (height - 1 - y) * width + x;
                var p = normal[i]; var challenge = noShadow[i];
                if (Delta(p, challenge) <= ChannelTolerance) continue;
                int difference = p.r + p.g + p.b - challenge.r - challenge.g - challenge.b;
                if (difference < -3) ++darker;
                if (difference > 3) ++lighter;
            }
            return darker > 8 && darker > lighter ? null : "Removing shadow must remove a measurable darkening contribution.";
        }
    }
}