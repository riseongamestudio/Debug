using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using RiseOn.Utils.Editor.SearchWindow;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Build.Profile;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RiseOn.Debug.Editor {
    public static class DebugBuild {
        internal sealed class Request {
            internal DebugBuildType type;
            internal BuildTarget target;
            internal string hash;
            internal DebugToolsConfig config;
            internal bool injected;
        }
        internal static Request activeRequest;
        /// <summary>The current BuildPlayer request; builds outside the adapter are Final.</summary>
        public static DebugBuildType CurrentType => activeRequest?.type ?? DebugBuildType.Final;
        internal static readonly string[] reservedSymbols = { "DEBUG_BUILD_TESTER", "DEBUG_BUILD_MARKETING", "DEBUG_TOOLS", "DEBUG_REQUEST_ADAPTER" };
        public static DebugBuildType ParseArguments(string[] arguments) {
            if (arguments == null) throw new ArgumentNullException(nameof(arguments));
            var found = false; var type = DebugBuildType.Final;
            for (var i = 0; i < arguments.Length; ++i) {
                if (arguments[i] is not "-riseonBuildType") {
                    if (arguments[i].StartsWith("-riseonBuildType", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Use exactly -riseonBuildType Final|Tester|Marketing.");
                    continue;
                }
                if (found) throw new ArgumentException("Duplicate -riseonBuildType argument."); found = true;
                if (++i >= arguments.Length) throw new ArgumentException("Missing -riseonBuildType value.");
                type = arguments[i] switch { "Final" => DebugBuildType.Final, "Tester" => DebugBuildType.Tester, "Marketing" => DebugBuildType.Marketing, _ => throw new ArgumentException("Invalid -riseonBuildType value: " + arguments[i]) };
            }
            return type;
        }
        public static BuildReport BuildPlayer(BuildPlayerOptions options, DebugBuildType type) {
            if (activeRequest != null) throw new InvalidOperationException("A Debug build request is already active.");
            DebugCompiler.Validate(); ValidateType(type); ValidateSymbols(options);
            ValidateArguments(type, Environment.GetCommandLineArgs());
            ValidateInstrumentation(type, options.options);
            var settings = DebugProjectSettings.Find();
            var extra = (options.extraScriptingDefines ?? Array.Empty<string>()).ToList();
            if (type is not DebugBuildType.Final) {
                extra.Add(type is DebugBuildType.Tester ? "DEBUG_BUILD_TESTER" : "DEBUG_BUILD_MARKETING");
                extra.Add("DEBUG_TOOLS"); extra.Add("DEBUG_REQUEST_ADAPTER");
            }
            options.extraScriptingDefines = extra.ToArray();
            activeRequest = new Request { type = type, target = options.target, hash = settings.Hash(), config = JsonUtility.FromJson<DebugToolsConfig>(JsonUtility.ToJson(settings.tools)) };
            // Preserve Unity asset references in the frozen config.
            activeRequest.config.panel = settings.tools.panel; activeRequest.config.style = settings.tools.style;
            try { return BuildPipeline.BuildPlayer(options); }
            finally { activeRequest = null; }
        }
        internal static void ValidateType(DebugBuildType type) {
            if (type is not (DebugBuildType.Final or DebugBuildType.Tester or DebugBuildType.Marketing)) throw new ArgumentOutOfRangeException(nameof(type));
        }
        internal static void ValidateArguments(DebugBuildType type, string[] arguments) {
            var requested = ParseArguments(arguments);
            if (arguments.Contains("-riseonBuildType") && requested != type) throw new BuildFailedException("The adapter type does not match -riseonBuildType. Resolve the argument before calling DebugBuild.BuildPlayer.");
        }
        internal static void ValidateInstrumentation(DebugBuildType type, BuildOptions options) {
            const BuildOptions forbidden = BuildOptions.Development | BuildOptions.AllowDebugging | BuildOptions.ConnectWithProfiler | BuildOptions.EnableDeepProfilingSupport;
            if (type is DebugBuildType.Final && (options & forbidden) is not 0) throw new BuildFailedException("Final cannot use Development, Script Debugging, Autoconnect Profiler, or Deep Profiling. Open Build Profiles / Player settings.");
        }
        internal static void ValidateSymbols(BuildPlayerOptions options) {
            var global = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(options.target))).Split(';');
            var custom = options.extraScriptingDefines ?? Array.Empty<string>();
            var profile = BuildProfile.GetActiveBuildProfile();
            var reserved = global.Concat(custom).Concat(profile == null ? Array.Empty<string>() : profile.scriptingDefines).Where(s => reservedSymbols.Contains(s)).Distinct().ToArray();
            if (reserved.Length > 0) throw new BuildFailedException("Reserved Debug defines were set manually: " + string.Join(", ", reserved) + ". Remove them from Player/Profile/custom options and use DebugBuild.BuildPlayer.");
        }
    }

    internal sealed class DebugBuildProcessor : IPreprocessBuildWithReport, IProcessSceneWithReport {
        public int callbackOrder => -32000;
        public void OnPreprocessBuild(BuildReport report) {
            DebugCompiler.Validate();
            var requested = DebugBuild.ParseArguments(Environment.GetCommandLineArgs());
            var active = DebugBuild.activeRequest;
            if (active == null && requested is not DebugBuildType.Final) throw new BuildFailedException("Non-Final CLI requests require an -executeMethod entry that calls DebugBuild.BuildPlayer. Native -build bypasses the adapter.");
            var type = active?.type ?? DebugBuildType.Final;
            DebugBuild.ValidateInstrumentation(type, report.summary.options);
            var options = new BuildPlayerOptions { target = report.summary.platform };
            DebugBuild.ValidateSymbols(options);
            if (active != null && (active.target != report.summary.platform || active.hash != DebugProjectSettings.Find().Hash())) throw new BuildFailedException("Debug request snapshot changed during build.");
        }
        public void OnProcessScene(Scene scene, BuildReport report) {
            if (report == null || !BuildPipeline.isBuildingPlayer) return;
            var active = DebugBuild.activeRequest;
            if (active == null || active.type is DebugBuildType.Final || active.injected) return;
            if (active.hash != DebugProjectSettings.Find().Hash()) throw new BuildFailedException("Debug authoring changed after request preparation.");
            var host = new GameObject("RiseOn Debug"); SceneManager.MoveGameObjectToScene(host, scene);
            host.AddComponent<DebugHost>().config = active.config;
            active.injected = true;
        }
    }

    [InitializeOnLoad]
    internal static class DebugBuildHandler {
        static DebugBuildHandler() { BuildPlayerWindow.RegisterBuildPlayerHandler(DebugBuildWindow.ShowRequest); }
    }

    internal static class DebugBuildWindow {
        private static ChoiceSearchWindow pending;
        internal static void ShowRequest(BuildPlayerOptions options) {
            if (pending != null) { pending.Focus(); return; }
            var action = (options.options & BuildOptions.AutoRunPlayer) is not 0 ? "Build And Run" : "Build";
            var disclosure = "Target: " + options.target + "\nOutput: " + options.locationPathName + "\nChoose the type for this request. No selection is remembered.";
            // Keep the full destination on hover without interpreting its folders as choice submenus.
            var output = (options.locationPathName ?? "").Replace('\\', '/').TrimEnd('/');
            var name = output.Substring(output.LastIndexOf('/') + 1).Replace('\r', ' ').Replace('\n', ' ');
            var choices = new List<SearchChoice<int>> {
                new(options.target.ToString(), -1, "this build only", tooltip: disclosure),
                new(string.IsNullOrWhiteSpace(name) ? "Output not specified" : name, -1, "output", tooltip: disclosure)
            };
            var types = new[] { DebugBuildType.Final, DebugBuildType.Tester, DebugBuildType.Marketing };
            for (var i = 0; i < types.Length; ++i) choices.Add(new SearchChoice<int>(types[i].ToString(), i, tooltip: disclosure));
            choices.Add(new SearchChoice<int>("Cancel", -1));
            pending = ChoiceSearchWindow.Open(new Rect(0, 0, 1, 1), action + " type", choices, picked => {
                pending = null;
                if (picked < 0) return;
                var type = types[picked]; var request = options;
                EditorApplication.delayCall += () => {
                    try { DebugBuild.BuildPlayer(request, type); }
                    catch (Exception error) { UnityEngine.Debug.LogException(error); }
                };
            }, onCanceled: () => pending = null, mode: SearchWindowMode.Window, search: false);
            DebugSettingsActions.Center(pending);
        }
    }
}