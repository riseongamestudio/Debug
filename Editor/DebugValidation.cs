using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Debug.Editor {
    // Shared read-only validator. No compiler initialization or Play callbacks.
    internal static class DebugValidation {
        internal static string[] Issues(DebugProjectSettings settings) {
            if (settings == null) return new[] { "Create Debug settings, then " + DebugApply.Label + " before Play or build." };
            var errors = new List<string>();
            if (settings.version is not 1) errors.Add("Unsupported Debug settings version.");
            if (settings.flags.Any(f => f.id < 1) || settings.flags.Select(f => f.id).Distinct().Count() != settings.flags.Count) errors.Add("Flag IDs must be positive and unique.");
            if (settings.flags.Select(f => f.key).Distinct().Count() != settings.flags.Count) errors.Add("Flag keys must be unique.");
            foreach (var flag in settings.flags) {
                if (!Regex.IsMatch(flag.key ?? "", "^[A-Za-z_][A-Za-z0-9_]*$") || csharpKeywords.Contains(flag.key) || flag.key is "DebugFlags" or "DebugFlagKey") errors.Add("Invalid C# flag key: " + flag.key);
                foreach (DebugBuildType type in new[] { DebugBuildType.Final, DebugBuildType.Tester, DebugBuildType.Marketing }) {
                    try { DebugFlagCompiler.Translate(flag.condition, type); } catch (Exception error) { errors.Add(flag.key + ": " + error.Message); break; }
                }
            }
            errors.AddRange(settings.tools.Validate());
            var assets = new UnityEngine.Object[] { settings.tools.panel, settings.tools.style, settings.tools.panel == null ? null : settings.tools.panel.themeStyleSheet }.Where(asset => asset != null).ToArray();
            var preloaded = PlayerSettings.GetPreloadedAssets();
            foreach (var asset in assets) {
                var path = AssetDatabase.GetAssetPath(asset);
                if (path.IndexOf("/Resources/", StringComparison.OrdinalIgnoreCase) >= 0 || path.IndexOf("/StreamingAssets/", StringComparison.OrdinalIgnoreCase) >= 0 || preloaded.Contains(asset)) errors.Add("Debug tool assets must be outside Resources/StreamingAssets/preloaded assets: " + path);
            }
            return errors.ToArray();
        }
        private static readonly HashSet<string> csharpKeywords = new("abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while".Split(' '));
    }
}