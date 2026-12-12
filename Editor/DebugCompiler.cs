using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Editor {
    [InitializeOnLoad]
    internal static class DebugCompiler {
        internal const string SharedInput = "Assets/RiseOn/Debug/Generated/Debug.RiseOnDebugGenerator.additionalfile";
        internal const string LocalInput = "Assets/RiseOn/Debug/Generated/Local/DebugPlay.RiseOnDebugGenerator.additionalfile";
        internal const string Snapshot = "UserSettings/RiseOnDebugSnapshot.json";
        private const string ThemePath = "Assets/RiseOn/Debug/DebugTheme.tss";
        private const string PanelPath = "Assets/RiseOn/Debug/DebugPanel.asset";
        static DebugCompiler() {
            DebugToolsSdk.editorConfig = () => { Validate(); return DebugProjectSettings.Find().tools; };
            EditorApplication.playModeStateChanged += state => {
                if (state is not PlayModeStateChange.ExitingEditMode) return;
                try { Validate(); if (DebugSdk.BuildType != DebugPlaySettings.instance.selection || DebugCompiled.ConfigHash != DebugProjectSettings.Find().Hash()) throw new BuildFailedException("Debug authoring or Play selection is not compiled. " + DebugApply.Label + " and wait for compilation."); }
                catch (Exception error) { EditorApplication.isPlaying = false; UnityEngine.Debug.LogError(error.Message); }
            };
        }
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
        internal static void Validate() {
            DebugBuild.ValidateSymbols(new BuildPlayerOptions { target = EditorUserBuildSettings.activeBuildTarget });
            var settings = DebugProjectSettings.Find(); var issues = Issues(settings);
            if (issues.Length > 0) throw new BuildFailedException(string.Join("\n", issues));
            if (!IsApplied(settings)) throw new BuildFailedException(UnappliedReason(settings));
            if (settings.tools.panel == null || settings.tools.style == null || settings.tools.panel.themeStyleSheet == null) throw new BuildFailedException("Debug panel/theme/style is missing. " + DebugApply.Label + ".");
        }
        internal static void Apply(DebugProjectSettings settings) {
            Undo.RecordObject(settings, DebugApply.Label);
            foreach (var element in DebugCatalog.Elements) settings.tools.layout.Remember(element.Key, element.Label, element.Source, element.Category);
            foreach (var flag in settings.flags) if (flag.id is 0) flag.id = settings.nextId++;
            var issues = Issues(settings); if (issues.Length > 0) throw new InvalidOperationException(string.Join("\n", issues));
            ValidateDeletedFlags(settings);
            Directory.CreateDirectory(Path.GetDirectoryName(SharedInput));
            if (!File.Exists(ThemePath)) File.WriteAllText(ThemePath, "@import url(\"unity-theme://default\");", new UTF8Encoding(false));
            AssetDatabase.ImportAsset(ThemePath);
            if (settings.tools.panel == null) {
                var panel = ScriptableObject.CreateInstance<PanelSettings>(); panel.name = "Debug Panel";
                panel.scaleMode = PanelScaleMode.ScaleWithScreenSize; panel.referenceResolution = new(360, 720); panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight; panel.match = 0.5f;
                panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
                panel.sortingOrder = settings.tools.sortingOrder;
                AssetDatabase.CreateAsset(panel, PanelPath); settings.tools.panel = panel;
            }
            if (settings.tools.style == null) settings.tools.style = AssetDatabase.LoadAssetAtPath<StyleSheet>("Packages/com.riseon.debug/Runtime/Tools/Assets/Debug.uss");
            if (settings.tools.style == null) throw new InvalidOperationException("Debug stylesheet is missing from the installed package.");
            settings.tools.layout.appliedVersion = DebugApply.Version;
            EditorUtility.SetDirty(settings); DeferredSave.Request(settings);
            File.WriteAllText(SharedInput, BuildInput(settings), new UTF8Encoding(false));
            WriteSnapshot(settings);
            WritePlayInput(); AssetDatabase.ImportAsset(SharedInput); UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();

            static void ValidateDeletedFlags(DebugProjectSettings settings) {
                if (!File.Exists(SharedInput)) return;
                var ids = new HashSet<int>(settings.flags.Select(f => f.id));
                var removed = File.ReadAllLines(SharedInput).Select(l => l.Split('|')).Where(f => f.Length is 7 && f[0] is "F" && !ids.Contains(int.Parse(f[1]))).ToArray();
                if (removed.Length is 0) return;
                var usages = DebugFlagUsage.Paths(removed.Select(f => int.Parse(f[1])).ToArray());
                if (usages.Length > 0) throw new InvalidOperationException("Deleted Debug flags are used in " + string.Join(", ", usages) + ". Remove/reassign the component before " + DebugApply.Label + ".");
                var plan = CodeRename.Preview(typeof(DebugFlags), removed.Select(f => (f[2], "__DeletedDebugFlag" + f[1])).ToArray());
                var keys = CodeRename.Preview(typeof(DebugFlagKey), removed.Select(f => (f[2], "__DeletedDebugFlag" + f[1])).ToArray());
                if (plan.Paths.Count + keys.Paths.Count > 0) throw new InvalidOperationException("Deleted flag callers remain: " + string.Join(", ", plan.Paths.Concat(keys.Paths).Distinct()));
            }
        }
        internal static bool IsApplied(DebugProjectSettings settings) {
            if (settings == null || settings.tools.layout.appliedVersion is not DebugApply.Version || !File.Exists(SharedInput)) return false;
            if (DebugCatalog.Elements.Any(e => !settings.tools.layout.bindings.Any(b => b.key == e.Key && b.category == e.Category))) return false;
            try { return File.ReadAllText(SharedInput).Replace("\r\n", "\n") == BuildInput(settings); }
            catch (InvalidOperationException) { return false; }
        }
        internal static string UnappliedReason(DebugProjectSettings settings) {
            if (settings != null && settings.tools.layout.appliedVersion is 0 && File.Exists(SharedInput)) return DebugApply.OlderSettings;
            return "Debug authoring, catalog or generated input has unapplied changes. " + DebugApply.Required;
        }
        private static string BuildInput(DebugProjectSettings settings) {
            var text = new StringBuilder("V|1\nH|" + settings.Hash() + "\nT|1|" + settings.tester.Bits + "\nT|2|" + settings.marketing.Bits + "\n");
            foreach (var flag in settings.flags) {
                var values = new[] { DebugBuildType.Final, DebugBuildType.Tester, DebugBuildType.Marketing }.Select(t => DebugFlagCompiler.Translate(flag.condition, t)).ToArray();
                text.Append("F|" + flag.id + "|" + flag.key + "|" + string.Join("|", values.Select(v => v.Result ? "1" : "0")) + "|" + values[0].Expression.Replace("|", "¦")).Append('\n');
            }
            var config = JsonUtility.FromJson<DebugToolsConfig>(JsonUtility.ToJson(settings.tools)); config.panel = null; config.style = null;
            text.Append("D|" + JsonUtility.ToJson(config)).Append('\n');
            return text.ToString();
        }
        internal static void WritePlayInput() {
            Directory.CreateDirectory(Path.GetDirectoryName(LocalInput));
            File.WriteAllText(LocalInput, "P|" + (int)DebugPlaySettings.instance.selection, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(LocalInput), ".gitignore"), "*\n", new UTF8Encoding(false));
            AssetDatabase.ImportAsset(LocalInput); UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
        }
        internal static void WriteSnapshot(DebugProjectSettings settings) {
            Directory.CreateDirectory("UserSettings"); File.WriteAllText(Snapshot, EditorJsonUtility.ToJson(settings));
        }
        internal static bool Changed(DebugProjectSettings settings, string entrySnapshot) {
            if (entrySnapshot == null) return true;
            var previous = ScriptableObject.CreateInstance<DebugProjectSettings>();
            try {
                EditorJsonUtility.FromJsonOverwrite(entrySnapshot, previous);
                return previous.Hash() != settings.Hash();
            } finally { UnityEngine.Object.DestroyImmediate(previous); }
        }
        internal static void Discard(DebugProjectSettings settings, string entrySnapshot) {
            if (File.Exists(Snapshot)) { Revert(settings); return; }
            if (entrySnapshot == null) throw new InvalidOperationException("No authoring snapshot exists. Keep the edits and use " + DebugApply.Label + " from the page.");
            Undo.RecordObject(settings, "Discard Debug authoring"); EditorJsonUtility.FromJsonOverwrite(entrySnapshot, settings); EditorUtility.SetDirty(settings); DeferredSave.Request(settings);
        }
        internal static void Revert(DebugProjectSettings settings) {
            if (!File.Exists(Snapshot)) throw new InvalidOperationException("No matching local snapshot. Use " + DebugApply.Label + " with a valid configuration first.");
            Undo.RecordObject(settings, "Revert Debug authoring"); EditorJsonUtility.FromJsonOverwrite(File.ReadAllText(Snapshot), settings); EditorUtility.SetDirty(settings); DeferredSave.Request(settings);
        }
        internal static List<(string From, string To)> Renames(DebugProjectSettings settings) {
            if (!File.Exists(SharedInput)) return new();
            var old = File.ReadAllLines(SharedInput).Select(l => l.Split('|')).Where(f => f.Length is 7 && f[0] is "F").ToDictionary(f => int.Parse(f[1]), f => f[2]);
            return settings.flags.Where(f => old.TryGetValue(f.id, out var key) && key != f.key).Select(f => (old[f.id], f.key)).ToList();
        }

    }
}