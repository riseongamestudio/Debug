using System;
using UnityEngine;

namespace RiseOn.Debug {
    public static class DebugToolsSdk {
        internal static DebugHost host;
        internal static Func<DebugToolsConfig> editorConfig;
        public static event Action StateChanged;
        public static event Action<bool> VisibilityChangedEvent;
        public static bool IsOpen => host != null && host.IsOpen;
        public static bool IsCapturing => host != null && host.IsCapturing;
        public static bool CaptureReady => host != null && host.CaptureReady;
        public static bool StatsVisible { get => host != null && host.StatsVisible; set => Require().SetStats(value); }
        public static bool BubbleVisible { get => host != null && host.BubbleVisible; set => Require().SetBubbleVisible(value); }
        /// <summary>Whether the global UI toggle is hiding registered surfaces.</summary>
        public static bool IsUiHidden => host != null && host.UiHidden;
        public static void SetUiHidden(bool hidden) { Require().SetGlobalVisibility(!hidden); }
        public static string BuildInfo => $"Build: {DebugSdk.BuildType}\nVersion: {Application.version}\nBuild ID: {Application.buildGUID}\nDevice: {SystemInfo.deviceModel}\nOS: {SystemInfo.operatingSystem}\nUnity: {Application.unityVersion}";
        /// <summary>Build the cached command tree before the first user open.</summary>
        public static void Prewarm() { Require().PrewarmMenu(); }
        public static bool IsPrewarmed => host != null && host.MenuReady;
        public static void Open() { Require().ShowMenu(true); }
        public static void Close() { Require().ShowMenu(false); }
        public static void SetCaptureMode(bool capturing) { Require().Capture(capturing); }
        public static void ResetBubblePosition() { Require().ResetPosition(); }
        private static DebugHost Require() { return host != null ? host : throw new InvalidOperationException("Debug host is unavailable. " + DebugApply.Label + " and use a non-Final request."); }
        internal static void Changed() { StateChanged?.Invoke(); }
        internal static void VisibilityChanged(bool visible) { VisibilityChangedEvent?.Invoke(visible); }
        internal static void Reset() {
            if (host != null) UnityEngine.Object.DestroyImmediate(host.gameObject);
            host = null; StateChanged = null; VisibilityChangedEvent = null;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void CollectEarly() {
            if (DebugSdk.BuildType is DebugBuildType.Final) return;
            DebugLogs.Start(DebugToolDefaults.Create());
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Play() {
#if UNITY_EDITOR
            if (DebugSdk.BuildType is DebugBuildType.Final) return;
            if (editorConfig == null) throw new InvalidOperationException("Debug Editor configuration provider is missing.");
            var config = editorConfig();
            if (config == null) return; // Not configured. PlayCheck names the settings page.
            var host = new GameObject("RiseOn Debug").AddComponent<DebugHost>();
            host.Initialize(config);
#endif
        }
    }
}