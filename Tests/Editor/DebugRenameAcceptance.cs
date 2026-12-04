using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using RiseOn.Debug.Editor;
using RiseOn.Utils.Editor;
using UnityEditor;

namespace RiseOn.Debug.Tests {
    public static class DebugRenameAcceptance {
        private const string Caller = "Assets/Editor/DebugRenameCaller.cs";
        public static void Prepare() {
            if (!Environment.GetCommandLineArgs().Contains("-debugAcceptance")) throw new InvalidOperationException("Rename acceptance writes a fixture caller; pass -debugAcceptance in the disposable copy.");
            if (File.Exists(Caller)) throw new InvalidOperationException("Rename fixture already exists. Review it before rerunning Prepare.");
            File.WriteAllText(Caller, "internal static class DebugRenameCaller {\r\n    internal static bool Read() { return RiseOn.Debug.DebugFlags.TesterOnly; }\r\n    internal static RiseOn.Debug.DebugFlagKey Key => RiseOn.Debug.DebugFlagKey.TesterOnly;\r\n    internal const string Text = \"TesterOnly\"; // TesterOnly stays in comments.\r\n}", new UTF8Encoding(true));
            AssetDatabase.ImportAsset(Caller);
        }
        public static void Run() {
            var original = File.ReadAllBytes(Caller);
            var settings = DebugProjectSettings.Find();
            var flag = settings.flags.Single(f => f.key is "TesterOnly");
            var id = flag.id;
            try {
                flag.key = "TesterRenamed";
                var rename = new[] { ("TesterOnly", "TesterRenamed") };
                var flags = CodeRename.Preview(typeof(DebugFlags), rename);
                var keys = CodeRename.Preview(typeof(DebugFlagKey), rename);
                Assert.That(flags.Paths.Any(path => path.Replace('\\', '/').EndsWith(Caller, StringComparison.Ordinal)), Is.True);
                Assert.That(keys.Paths.Any(path => path.Replace('\\', '/').EndsWith(Caller, StringComparison.Ordinal)), Is.True);
                File.AppendAllText(Caller, "\r\n// Stale fixture edit");
                Assert.Throws<InvalidOperationException>(() => CodeRename.Apply(flags));
                File.WriteAllBytes(Caller, original);
                CodeRename.Apply(flags);
                CodeRename.Apply(CodeRename.Preview(typeof(DebugFlagKey), rename));
                var changed = File.ReadAllText(Caller);
                Assert.That(changed, Does.Contain("DebugFlags.TesterRenamed").And.Contain("DebugFlagKey.TesterRenamed"));
                Assert.That(changed, Does.Contain("\"TesterOnly\"").And.Contain("// TesterOnly stays in comments."));
                DebugCompiler.Revert(settings);
                Assert.That(settings.flags.Single(f => f.id == id).key, Is.EqualTo("TesterOnly"));
                Assert.That(File.ReadAllText(Caller), Is.EqualTo(changed), "Revert authoring must not undo refactored scripts.");
                File.WriteAllBytes(Caller, original);
                flag = settings.flags.Single(f => f.id == id); flag.key = "TesterRenamed";
                DebugCompiler.Apply(settings);
                Assert.That(File.ReadAllLines(DebugCompiler.SharedInput).Any(line => line.StartsWith("F|" + id + "|TesterRenamed|", StringComparison.Ordinal)), Is.True);
                File.WriteAllText(Path.Combine(DebugAcceptance.Evidence, "rename.txt"), "Passed: symbol-bound flag/key caller preview/refactor, stale preview rejection, comments/strings retained, stable serialized ID, Revert authoring without reverting scripts.");
            } finally {
                File.WriteAllBytes(Caller, original);
                settings.flags.Single(f => f.id == id).key = "TesterOnly";
                DebugCompiler.Apply(settings); AssetDatabase.SaveAssets();
            }
        }
    }
}