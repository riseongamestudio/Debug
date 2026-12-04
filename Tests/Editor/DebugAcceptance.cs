using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiseOn.Debug.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Player;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RiseOn.Debug.Tests {
    // Entry points are used only in a copied batchmode project with this package in testables.
    public static class DebugAcceptance {
        internal static string Evidence => Path.Combine(Directory.GetParent(Directory.GetParent(Application.dataPath).FullName).FullName, "evidence");
        public static void Setup() {
            if (!Environment.GetCommandLineArgs().Contains("-debugAcceptance")) throw new InvalidOperationException("Pass -debugAcceptance only in a disposable copied project. Setup creates fixture settings and a scene.");
            Directory.CreateDirectory(Evidence);
            var settings = DebugProjectSettings.Create();
            if (settings.flags.Count is 0) {
                settings.flags.Add(new DebugFlag { key = "TesterOnly", condition = new BuildTypeIs { type = DebugBuildType.Tester } });
                settings.flags.Add(new DebugFlag { key = "MarketingOnly", condition = new BuildTypeIs { type = DebugBuildType.Marketing } });
            }
            if (settings.tools.layout.tabs.Count is 0) settings.tools.layout.tabs.Add(new DebugTab { label = "Controls", groups = new() { new DebugGroup { label = "Fixture", rows = new() { new DebugRow() } } } });
            DebugCompiler.Apply(settings);
            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Camera", typeof(Camera));
            EditorSceneManager.SaveScene(scene, "Assets/Acceptance.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Acceptance.unity", true) };
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.riseon.debug.acceptance");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            UnityEngine.Debug.Log("DEBUG ACCEPTANCE SETUP APPLIED " + settings.Hash());
        }

        public static void BuildAndroid() {
            var type = DebugBuild.ParseArguments(Environment.GetCommandLineArgs());
            var clean = Environment.GetCommandLineArgs().Contains("-debugClean");
            var suffix = type + (clean ? "-clean" : "");
            var options = new BuildPlayerOptions {
                target = BuildTarget.Android,
                scenes = new[] { "Assets/Acceptance.unity" },
                locationPathName = Evidence + "/Android-" + suffix + ".apk",
                options = clean ? BuildOptions.CleanBuildCache : BuildOptions.None
            };
            var sharedBefore = File.ReadAllBytes(DebugCompiler.SharedInput);
            var definesBefore = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
            var report = DebugBuild.BuildPlayer(options, type);
            Assert.That(report.summary.result, Is.EqualTo(BuildResult.Succeeded));
            Assert.That(File.ReadAllBytes(DebugCompiler.SharedInput), Is.EqualTo(sharedBefore));
            Assert.That(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android), Is.EqualTo(definesBefore));
            File.WriteAllText(Evidence + "/Android-" + suffix + ".txt", $"Request={type}\nResult={report.summary.result}\nEditorPlay={DebugSdk.BuildType}\nOptions={options.options}\nGlobalDefinesUnchanged=true\nSharedInputUnchanged=true\n");
            UnityEngine.Debug.Log("DEBUG ACCEPTANCE ANDROID " + suffix + " " + report.summary.result);
        }

        public static void CompileMatrix() {
            foreach (var type in new[] { DebugBuild.ParseArguments(Environment.GetCommandLineArgs()) }) {
                var extra = type is DebugBuildType.Final ? Array.Empty<string>() : new[] { type is DebugBuildType.Tester ? "DEBUG_BUILD_TESTER" : "DEBUG_BUILD_MARKETING", "DEBUG_TOOLS", "DEBUG_REQUEST_ADAPTER" };
                var output = Evidence + "/Compile-" + type;
                Directory.CreateDirectory(output);
                var result = PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings { target = BuildTarget.Android, group = BuildTargetGroup.Android, extraScriptingDefines = extra }, output);
                var names = result.assemblies.Select(Path.GetFileNameWithoutExtension).ToArray();
                Assert.That(names, Does.Contain("RiseOn.Debug"));
                Assert.That(names.Contains("RiseOn.Debug.Tools"), Is.EqualTo(type is not DebugBuildType.Final));
                Assert.That(names.Contains("RiseOn.Debug.InputChecks"), Is.EqualTo(type is not DebugBuildType.Final));
                File.WriteAllLines(Evidence + "/Compile-" + type + ".txt", names);
                UnityEngine.Debug.Log("DEBUG ACCEPTANCE COMPILER " + type + " tools=" + names.Contains("RiseOn.Debug.Tools"));
            }
        }

        public static void SelectFinal() { DebugPlaySettings.instance.Select(DebugBuildType.Final); }
        public static void SelectTester() { DebugPlaySettings.instance.Select(DebugBuildType.Tester); }
        public static void SelectMarketing() { DebugPlaySettings.instance.Select(DebugBuildType.Marketing); }
        public static void ValidateCompilerInput() {
            if (!Environment.GetCommandLineArgs().Contains("-debugAcceptance")) throw new InvalidOperationException("Input validation mutates a fixture input; pass -debugAcceptance in the disposable copy.");
            var original = File.ReadAllBytes(DebugCompiler.SharedInput);
            var settings = DebugProjectSettings.Find();
            Assert.That(DebugCompiler.IsApplied(settings), Is.True);
            try {
                var lines = File.ReadAllLines(DebugCompiler.SharedInput);
                File.WriteAllLines(DebugCompiler.SharedInput, lines.Where(line => !line.StartsWith("D|", StringComparison.Ordinal)));
                Assert.That(DebugCompiler.IsApplied(settings), Is.False);
                Assert.Throws<BuildFailedException>(() => DebugCompiler.Validate());
            } finally { File.WriteAllBytes(DebugCompiler.SharedInput, original); }
            Assert.That(DebugCompiler.IsApplied(settings), Is.True);
            File.WriteAllText(Path.Combine(Evidence, "compiler-input-integrity.txt"), "Passed: removing tool defaults while retaining the config hash is rejected; original input restored.");
        }
        public static void RejectBypass() {
            Assert.That(DebugBuild.ParseArguments(Environment.GetCommandLineArgs()), Is.EqualTo(DebugBuildType.Tester));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { target = BuildTarget.StandaloneWindows64, scenes = new[] { "Assets/Acceptance.unity" }, locationPathName = Path.Combine(Evidence, "RejectedBypass/Rejected.exe") });
            Assert.That(report.summary.result, Is.EqualTo(BuildResult.Failed));
            File.WriteAllText(Path.Combine(Evidence, "bypass.txt"), "Passed: a direct BuildPipeline request with non-Final CLI type failed without invoking the adapter.");
        }
        public static void SettingsCapture() {
            SettingsService.OpenProjectSettings("Project/RiseOn/Debug");
            EditorApplication.delayCall += () => {
                var window = Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(w => w.GetType().Name is "SettingsWindow");
                File.WriteAllText(Path.Combine(Evidence, "settings-capture.txt"), window == null ? "Unity batchmode did not create a SettingsWindow. No settings screenshot could be captured; desktop pixels are not evidence of this page." : "SettingsWindow exists in batchmode. Screen pixel capture cannot certify its offscreen UI; visual/narrow-width verification remains pending.");
                EditorApplication.Exit(0);
            };
        }
    }
    internal sealed class DebugSceneAcceptance : IProcessSceneWithReport {
        public int callbackOrder => 32000;
        public void OnProcessScene(UnityEngine.SceneManagement.Scene scene, BuildReport report) {
            if (report == null || !Environment.GetCommandLineArgs().Contains("-debugVerifyScene")) return;
            var type = DebugBuild.activeRequest?.type ?? DebugBuildType.Final;
            var hosts = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DebugHost>(true)).ToArray();
            Assert.That(hosts.Length, Is.EqualTo(type is DebugBuildType.Final ? 0 : 1), "The fixture build has one scene; injection must follow this request, including cached builds.");
            if (hosts.Length > 0) { Assert.That(hosts[0].config.panel, Is.Not.Null); Assert.That(hosts[0].config.style, Is.Not.Null); }
            UnityEngine.Debug.Log("DEBUG ACCEPTANCE SCENE type=" + type + " hosts=" + hosts.Length);
        }
    }
}