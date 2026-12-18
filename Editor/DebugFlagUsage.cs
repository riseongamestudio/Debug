using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Debug.Editor {
    internal static class DebugFlagUsage {
        internal static string[] Paths(int[] ids = null) {
            var scripts = MonoImporter.GetAllRuntimeMonoScripts().Where(script => script.GetClass() != null && typeof(DebugFlagActivator).IsAssignableFrom(script.GetClass())).Select(script => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(script))).ToArray();
            return AssetFindUtility.Paths("t:Prefab").Concat(AssetFindUtility.Paths("t:Scene")).Distinct().Where(path => {
                if (!path.StartsWith("Assets/", StringComparison.Ordinal)) return false;
                var text = File.ReadAllText(path);
                if (!text.StartsWith("%YAML", StringComparison.Ordinal)) throw new InvalidOperationException("Use Force Text serialization before checking Debug flag usages: " + path);
                foreach (var block in Regex.Split(text, @"(?m)^--- !u!")) {
                    if (!scripts.Any(guid => Regex.IsMatch(block, @"m_Script: \{[^\r\n]*guid: " + guid + @"\b"))) continue;
                    if (ids == null || ids.Any(id => Regex.IsMatch(block, @"(?m)^  flag: " + id + @"\s*$"))) return true;
                }
                return false;
            }).ToArray();
        }
    }
}