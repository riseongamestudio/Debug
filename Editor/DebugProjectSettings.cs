using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RiseOn.Core.Editor;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Debug.Editor {
    internal sealed class DebugProjectSettings : ScriptableObject {
        [SerializeField, HideInInspector] internal int version = 1;
        [SerializeField, HideInInspector] internal int nextId = 1;
        [SerializeField] internal List<DebugFlag> flags = new();
        [SerializeField] internal DebugFeatures tester = new();
        [SerializeField] internal DebugFeatures marketing = new();
        [SerializeField] internal DebugToolsConfig tools = new();
        internal const string Path = "Assets/RiseOn/Debug/Editor/Resources/DebugSettings.asset";
        internal static DebugProjectSettings Find() {
            var paths = AssetFindUtility.Paths("t:DebugProjectSettings").ToArray();
            if (paths.Length > 1) throw new InvalidOperationException("Multiple Debug settings assets: " + string.Join(", ", paths));
            return paths.Length is 0 ? null : AssetDatabase.LoadAssetAtPath<DebugProjectSettings>(paths[0]);
        }
        internal static DebugProjectSettings Create() {
            var existing = Find(); if (existing != null) return existing;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)); AssetDatabase.Refresh();
            var settings = CreateInstance<DebugProjectSettings>(); AssetDatabase.CreateAsset(settings, Path); DeferredSave.Request(settings); return settings;
        }
        internal string Hash() {
            using var sha = SHA256.Create();
            var input = new StringBuilder(EditorJsonUtility.ToJson(this));
            foreach (var flag in flags) {
                foreach (var type in new[] { DebugBuildType.Final, DebugBuildType.Tester, DebugBuildType.Marketing }) {
                    try { var value = DebugFlagCompiler.Translate(flag.condition, type); input.Append('|').Append(value.Expression).Append(':').Append(value.Result); }
                    catch (InvalidOperationException error) { input.Append("|invalid:").Append(error.Message); }
                }
            }
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(input.ToString()))).Replace("-", "").ToLowerInvariant();
        }
    }
}