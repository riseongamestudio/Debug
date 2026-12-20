using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Editor {
    internal sealed class DebugSetupBackend : IDebugSetupBackend {
        internal const string LocalIgnore = "Assets/RiseOn/Debug/Generated/Local/.gitignore";
        public string Revision => RiseOn.Core.Editor.Revision.Current();
        public bool Playing => EditorApplication.isPlayingOrWillChangePlaymode;
        public string State => AuthoringState();

        internal static string AuthoringState() {
            var owner = DebugProjectSettings.Find();
            var paths = new[] { DebugCompiler.SharedInput, DebugCompiler.LocalInput, LocalIgnore, DebugCompiler.Snapshot, DebugCompiler.ThemePath, DebugCompiler.PanelPath };
            return Hash(Encoding.UTF8.GetBytes((owner == null ? "absent" : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(owner)) + "\n" + AssetDatabase.GetAssetPath(owner) + "\n" + owner.Hash())
                + "\n" + (int)DebugPlaySettings.instance.selection + "\n" + EditorApplication.isPlayingOrWillChangePlaymode
                + "\n" + (owner == null ? "" : string.Join("\n", new UnityEngine.Object[] { owner, owner.tools.panel, owner.tools.style, owner.tools.panel == null ? null : owner.tools.panel.themeStyleSheet }
                    .Where(asset => asset != null).Select(asset => AssetDatabase.GetAssetPath(asset) + ":" + FileHash(AssetDatabase.GetAssetPath(asset)) + ":" + FileHash(AssetDatabase.GetAssetPath(asset) + ".meta") + ":" + EditorJsonUtility.ToJson(asset))))
                + "\n" + string.Join("\n", DebugCatalog.Elements.OrderBy(element => element.Key, StringComparer.Ordinal).Select(element =>
                    JsonUtility.ToJson(new CatalogEntry { key = element.Key, label = element.Label, source = element.Source, kind = element.Kind, category = element.Category, availability = element.AvailabilitySource })))
                + "\n" + string.Join("\n", paths.Select(path => path + ":" + FileHash(path) + ":" + FileHash(path + ".meta")))));
        }
        [Serializable] sealed class CatalogEntry { public string key, label, source, kind, category, availability; }

        public List<FileChange> Preview(string id) {
            var owner = DebugProjectSettings.Find();
            var changes = new List<FileChange>();
            if (owner != null && !AssetDatabase.GetAssetPath(owner).StartsWith("Assets/", StringComparison.Ordinal))
                throw new InvalidOperationException("Debug settings must be a project-owned asset.");
            if (id == DebugSetupAction.Create) {
                if (owner != null) return changes;
                RequireFree(DebugProjectSettings.Path);
                changes.Add(Change(DebugProjectSettings.Path));
                AddMetadata(changes, new[] { DebugProjectSettings.Path });
                return Sorted(changes);
            }
            if (owner == null) throw new InvalidOperationException("Create Debug settings before preparing the command catalog.");
            var path = AssetDatabase.GetAssetPath(owner);
            var prepared = UnityEngine.Object.Instantiate(owner);
            try {
                prepared.name = owner.name;
                // Preview runs the compiler's normalization on a temporary copy only.
                DebugCompiler.PrepareAuthoring(prepared);
                var issues = DebugValidation.Issues(prepared);
                if (issues.Length > 0) throw new InvalidOperationException("Debug settings are invalid. Review settings before preparing the catalog.");
                RefuseCallerRefactors(prepared);
                var style = AssetDatabase.LoadAssetAtPath<StyleSheet>("Packages/com.riseon.debug/Runtime/Tools/Assets/Debug.uss");
                if (owner.tools.style == null && style == null) throw new InvalidOperationException("The installed Debug stylesheet is missing.");
                if (owner.tools.panel != null && owner.tools.panel.themeStyleSheet == null) throw new InvalidOperationException("Assign a valid theme to the Debug panel before using the headless command catalog action.");
                if (owner.tools.panel == null) RequireFree(DebugCompiler.PanelPath);
                if (!File.Exists(DebugCompiler.ThemePath)) RequireFree(DebugCompiler.ThemePath);
                var local = "P|" + (int)DebugPlaySettings.instance.selection;
                var normalized = owner.Hash() == prepared.Hash();
                if (normalized && DebugCompiler.IsApplied(owner) && owner.tools.panel != null && owner.tools.panel.themeStyleSheet != null && owner.tools.style != null
                    && Matches(DebugCompiler.LocalInput, local) && Matches(LocalIgnore, "*\n") && File.Exists(DebugCompiler.ThemePath)) return changes;

                // The compiler saves settings, even when only the catalog or local Play input changed.
                changes.Add(Change(path));
                changes.Add(Change(DebugCompiler.SharedInput));
                changes.Add(Change(DebugCompiler.Snapshot));
                changes.Add(Change(DebugCompiler.LocalInput, Hash(Encoding.UTF8.GetBytes(local))));
                changes.Add(Change(LocalIgnore, Hash(Encoding.UTF8.GetBytes("*\n"))));
                if (!File.Exists(DebugCompiler.ThemePath)) changes.Add(Change(DebugCompiler.ThemePath, Hash(Encoding.UTF8.GetBytes("@import url(\"unity-theme://default\");"))));
                if (owner.tools.panel == null) changes.Add(Change(DebugCompiler.PanelPath));
                AddMetadata(changes, changes.Where(change => change.path.StartsWith("Assets/", StringComparison.Ordinal)).Select(change => change.path).ToArray());
                return Sorted(changes);
            } finally { UnityEngine.Object.DestroyImmediate(prepared); }
        }

        internal static void RefuseCallerRefactors(DebugProjectSettings prepared) {
            if (!File.Exists(DebugCompiler.SharedInput)) return;
            var old = File.ReadAllLines(DebugCompiler.SharedInput).Select(line => line.Split('|')).Where(fields => fields.Length == 7 && fields[0] == "F").ToArray();
            foreach (var fields in old) {
                if (!int.TryParse(fields[1], out var id)) throw new InvalidOperationException("The existing Debug flag input is invalid.");
                var current = prepared.flags.SingleOrDefault(flag => flag.id == id);
                // CodeRename and deleted component analysis can display progress UI.
                if (current == null || current.key != fields[2]) throw new InvalidOperationException("Flag renames and removals require the production refactor workflow before using the headless command catalog action.");
            }
        }
        public void Apply(string id) {
            if (id == DebugSetupAction.Create) {
                var settings = DebugProjectSettings.Create();
                AssetDatabase.SaveAssetIfDirty(settings);
            } else {
                var settings = DebugProjectSettings.Find();
                DebugCompiler.Apply(settings);
                AssetDatabase.SaveAssetIfDirty(settings);
            }
        }
        public List<FileChange> Readback(List<FileChange> changes) => changes.Select(change => new FileChange(change.path, change.beforeHash, FileHash(change.path), change.operation)).ToList();
        static void RequireFree(string path) {
            if (File.Exists(path) || Directory.Exists(path) || File.Exists(path + ".meta") || AssetDatabase.LoadMainAssetAtPath(path) != null)
                throw new InvalidOperationException("A Debug output path is occupied. Resolve the existing asset before creating settings or catalog assets.");
        }
        static bool Matches(string path, string contents) => File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(Encoding.UTF8.GetBytes(contents));
        static List<FileChange> Sorted(List<FileChange> changes) => changes.OrderBy(change => change.path, StringComparer.Ordinal).ToList();
        static FileChange Change(string path, string after = "") => new(path, FileHash(path), after, File.Exists(path) ? "update" : "create");
        static string FileHash(string path) => File.Exists(path) ? Hash(File.ReadAllBytes(path)) : "";
        internal static string Hash(byte[] bytes) { using var sha = SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static void AddMetadata(List<FileChange> changes, IEnumerable<string> outputs) {
            foreach (var output in outputs) {
                var path = output;
                while (path.StartsWith("Assets/", StringComparison.Ordinal)) {
                    if (!Path.GetFileName(path).StartsWith(".", StringComparison.Ordinal) && !File.Exists(path + ".meta") && !changes.Any(change => change.path == path + ".meta")) changes.Add(Change(path + ".meta"));
                    path = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "";
                }
            }
        }
    }
}