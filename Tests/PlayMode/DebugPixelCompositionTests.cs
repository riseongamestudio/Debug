using System;
using NUnit.Framework;
using UnityEngine;

namespace RiseOn.Debug.Tests {
    public sealed class DebugPixelCompositionTests {
        private const int Width = 80, Height = 40;
        private static Color32[] Solid(Color32 color) {
            var result = new Color32[Width * Height];
            for (int i = 0; i < result.Length; ++i) result[i] = color;
            return result;
        }
        private static void Text(Color32[] pixels, Color32 outline) {
            foreach (int y in new[] { 5, 25 }) for (int x = 10; x < 40; ++x) {
                pixels[y * Width + x] = new Color32(255, 255, 255, 255);
                pixels[(y + 1) * Width + x] = outline;
            }
        }
        [TestCase(false), TestCase(true)]
        public void OriginalDeclaredGrayCallersRemainCompatible(bool srgb) {
            var clear = srgb ? new Color32(149, 170, 188, 255) : new Color32(77, 102, 128, 255);
            // Independent known values for black alpha=.24 composition under the two transfers.
            var panel = srgb ? new Color32(131, 150, 166, 255) : new Color32(59, 78, 97, 255);
            var pixels = Solid(panel); Text(pixels, new Color32(0, 0, 0, 255));
            Assert.That(DebugPixelValidation.Hud(pixels, Solid(clear), Width, Height, 0, 0, Width, Height), Is.Null);
            Assert.That(DebugPixelValidation.Hud(pixels, Solid(clear), Width, Height, 0, 0, Width, Height, .24, srgb), Is.Null);
        }
        [Test]
        public void BrightAntialiasedOutlineUsesContrastAgainstTheComposedPanel() {
            var pixels = Solid(new Color32(218, 218, 218, 255));
            // This edge is visibly darker than panel218 but never reaches the old absolute100 threshold.
            Text(pixels, new Color32(150, 150, 150, 255));
            Assert.That(DebugPixelValidation.Hud(pixels, Solid(new Color32(246, 246, 246, 255)), Width, Height, 0, 0, Width, Height, .24, true), Is.Null);
        }
        [Test]
        public void BrightComposedPanelCannotMasqueradeAsWhiteText() {
            Assert.That(DebugPixelValidation.Hud(Solid(new Color32(218, 218, 218, 255)), Solid(new Color32(246, 246, 246, 255)), Width, Height, 0, 0, Width, Height, .24, true), Is.Not.Null);
        }
        [Test]
        public void DarkComposedPanelCannotMasqueradeAsAnOutline() {
            var panel = new Color32(46, 46, 46, 255); var pixels = Solid(panel); Text(pixels, panel);
            Assert.That(DebugPixelValidation.Hud(pixels, Solid(new Color32(53, 53, 53, 255)), Width, Height, 0, 0, Width, Height, .24, true), Is.Not.Null);
        }
        [Test]
        public void ShadowMustMakeAnIndependentContribution() {
            var pixels = Solid(new Color32(218, 218, 218, 255)); Text(pixels, new Color32(150, 150, 150, 255));
            Assert.That(DebugPixelValidation.HudDecorations(pixels, pixels, Solid(new Color32(246, 246, 246, 255)), Width, Height, 0, 0, Width, Height, .24, true), Is.Not.Null);
        }
        [Test]
        public void UnobservableBlackBackdropCannotProveTranslucency() {
            var clear = Solid(new Color32(0, 0, 0, 255)); var pixels = Solid(new Color32(0, 0, 0, 255));
            Text(pixels, new Color32(0, 0, 0, 255));
            Assert.That(DebugPixelValidation.Hud(pixels, clear, Width, Height, 0, 0, Width, Height, .24, true), Is.Not.Null);
        }
        [TestCase("missing-panel"), TestCase("opaque-panel"), TestCase("white-rectangle"), TestCase("no-white-cores")]
        [TestCase("missing-second-line"), TestCase("no-outline"), TestCase("transparent"), TestCase("wrong-alpha")]
        public void InvalidCompositionMutantsCannotPass(string mutant) {
            var clear = new Color32(246, 246, 246, 255); var panel = new Color32(218, 218, 218, 255);
            var pixels = Solid(panel); Text(pixels, new Color32(150, 150, 150, 255));
            for (int i = 0; i < pixels.Length; ++i) {
                var p = pixels[i]; bool background = p.r == 218, face = p.r == 255, edge = p.r == 150;
                if (mutant == "missing-panel" && background) pixels[i] = clear;
                if (mutant == "opaque-panel" && background) pixels[i] = new Color32(0, 0, 0, 255);
                if (mutant == "white-rectangle") pixels[i] = new Color32(255, 255, 255, 255);
                if (mutant == "no-white-cores" && face) pixels[i] = new Color32(240, 240, 240, 255);
                if (mutant == "missing-second-line" && i / Width >= Height / 2) pixels[i] = panel;
                if (mutant == "no-outline" && edge) pixels[i] = panel;
                if (mutant == "transparent") pixels[i] = new Color32(p.r, p.g, p.b, 0);
            }
            Assert.That(DebugPixelValidation.Hud(pixels, Solid(clear), Width, Height, 0, 0, Width, Height, mutant == "wrong-alpha" ? .5 : .24, true), Is.Not.Null);
        }
    }
}