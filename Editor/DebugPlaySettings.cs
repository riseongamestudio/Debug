using System;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Debug.Editor {
    [FilePath("UserSettings/RiseOnDebug.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class DebugPlaySettings : ScriptableSingleton<DebugPlaySettings> {
        [SerializeField] internal DebugBuildType selection = DebugBuildType.Tester;
        internal void Select(DebugBuildType type) {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Stop Play and wait for compilation before changing the Editor Play type.");
            selection = type; Save(true); DebugCompiler.WritePlayInput();
        }
    }
}