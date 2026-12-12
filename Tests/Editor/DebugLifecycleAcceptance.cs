using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug.Tests {
    public static class DebugLifecycleAcceptance {
        private static int sessions;
        private static bool originalEnabled;
        private static EnterPlayModeOptions originalOptions;
        private static bool checkPending, enterPending;
        public static void Run() {
            originalEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            originalOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
            EditorApplication.playModeStateChanged += Changed;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }
        private static void Changed(PlayModeStateChange state) {
            try {
                UnityEngine.Debug.Log("DEBUG LIFECYCLE " + state);
                if (state is PlayModeStateChange.EnteredPlayMode) checkPending = true;
                if (state is not PlayModeStateChange.EnteredEditMode) return;
                if (sessions < 2) enterPending = true;
                else Finish(null);
            } catch (Exception error) { Finish(error); }
        }
        private static void Tick() {
            if (checkPending) { checkPending = false; Check(); }
            else if (enterPending && !EditorApplication.isPlayingOrWillChangePlaymode) { enterPending = false; EditorApplication.isPlaying = true; }

            static void Check() {
                try {
                    ++sessions;
                    var hosts = UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Where(d => d.gameObject.name is "RiseOn Debug").ToArray();
                    if (hosts.Length is not 1) throw new InvalidOperationException("Expected one Debug host, got " + hosts.Length);
                    if (DebugToolsSdk.IsOpen || DebugToolsSdk.IsCapturing) throw new InvalidOperationException("A fresh Play session inherited menu or Capture state.");
                    if (DebugLogs.Buffer.Snapshot().Any(e => e.Message is "DEBUG PREVIOUS SESSION")) throw new InvalidOperationException("Collector retained the previous Play session.");
                    UnityEngine.Debug.Log("DEBUG PREVIOUS SESSION");
                    if (DebugLogs.Buffer.Snapshot().Count(e => e.Message is "DEBUG PREVIOUS SESSION") is not 1) throw new InvalidOperationException("Collector subscription did not fire exactly once.");
                    DebugToolsSdk.Open(); DebugToolsSdk.SetCaptureMode(true);
                    EditorApplication.isPlaying = false;
                } catch (Exception error) { Finish(error); }
            }
        }

        private static void Finish(Exception error) {
            EditorApplication.playModeStateChanged -= Changed;
            EditorApplication.update -= Tick;
            EditorSettings.enterPlayModeOptionsEnabled = originalEnabled;
            EditorSettings.enterPlayModeOptions = originalOptions;
            File.WriteAllText(Path.Combine(DebugAcceptance.Evidence, "lifecycle.txt"), error == null ? "Passed: two sessions with domain and scene reload disabled; one host/subscription; fresh menu/Capture/log state." : error.ToString());
            if (error != null) UnityEngine.Debug.LogException(error);
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}