using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiseOn.Debug {
    /// <summary>A value only; owners decide when to apply it. Declare a static field in a static partial class; the generator binds its member identity.</summary>
    public sealed class DebugPreference<T> {
        private string key;
        private readonly T initial;
        private readonly string schema;
        public DebugPreference(T defaultValue, string schema = "1") {
            if (string.IsNullOrWhiteSpace(schema)) throw new ArgumentException("Preference schema is required.");
            initial = defaultValue; this.schema = schema;
        }
        public T Value { get => DebugPrefs.Read(RequireKey(), initial); set => DebugPrefs.Write(RequireKey(), value); }
        public void BindGenerated(string memberAndType) { key = DebugPrefs.Key(memberAndType + ":" + schema); }
        private string RequireKey() { return key ?? throw new InvalidOperationException("DebugPreference must be a static field in a static partial class, bound by the Debug generator before use."); }
        public void Reset() { PlayerPrefs.DeleteKey(RequireKey()); }
    }

    internal static class DebugPrefs {
        private const string IndexKey = "RiseOn.Debug.PreferenceIndex";
        [Serializable] private sealed class ValueBox<T> { public T value; }
        [Serializable] private sealed class KeyIndex { public List<string> keys = new(); }
        internal static string Key(string member) { return "RiseOn.Debug:" + Application.identifier + ":" + DebugSdk.BuildType + ":" + member; }
        internal static T Read<T>(string key, T initial) {
            if (!PlayerPrefs.HasKey(key)) return initial;
            return JsonUtility.FromJson<ValueBox<T>>(PlayerPrefs.GetString(key)).value;
        }
        internal static void Write<T>(string key, T value) {
            var index = PlayerPrefs.HasKey(IndexKey) ? JsonUtility.FromJson<KeyIndex>(PlayerPrefs.GetString(IndexKey)) : new KeyIndex();
            if (!index.keys.Contains(key)) { index.keys.Add(key); PlayerPrefs.SetString(IndexKey, JsonUtility.ToJson(index)); }
            PlayerPrefs.SetString(key, JsonUtility.ToJson(new ValueBox<T> { value = value }));
        }
        internal static void Reset() {
            if (!PlayerPrefs.HasKey(IndexKey)) return;
            foreach (var key in JsonUtility.FromJson<KeyIndex>(PlayerPrefs.GetString(IndexKey)).keys) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(IndexKey); PlayerPrefs.Save();
        }
    }
}