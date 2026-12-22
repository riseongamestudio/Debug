using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using RiseOn.Debug.Generator;

internal static class Program {
    private const string Stub = @"namespace UnityEngine {
 public enum RuntimeInitializeLoadType { AfterAssembliesLoaded }
 public sealed class RuntimeInitializeOnLoadMethodAttribute : System.Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) {} }
 namespace Scripting { public sealed class AlwaysLinkAssemblyAttribute : System.Attribute {} }
 namespace UIElements { public class VisualElement { public void Add(VisualElement e) {} } public class Label : VisualElement { public Label(string s) {} } }
}
namespace UnityEditor { public sealed class InitializeOnLoadMethodAttribute : System.Attribute {} }
namespace Sirenix.OdinInspector { public sealed class PropertyRangeAttribute : System.Attribute { public PropertyRangeAttribute(double min,double max) {} } }
namespace RiseOn.Debug {
 public enum DebugBuildType { Final, Tester, Marketing }
 public enum DebugInputKind { Auto, Text, Digits, Integer, Decimal }
 public sealed class DebugActionAttribute : System.Attribute { public DebugActionAttribute(string label) {} public string Category {get;set;} public string Availability {get;set;} public string Confirmation {get;set;} }
 public sealed class DebugOptionAttribute : System.Attribute { public DebugOptionAttribute(string label) {} public string Category {get;set;} public string Availability {get;set;} public string Choices {get;set;} public DebugInputKind Input {get;set;} }
 public sealed class DebugElementAttribute : System.Attribute { public DebugElementAttribute(string label) {} public string Category {get;set;} public string Availability {get;set;} }
 public sealed class DebugParameterAttribute : System.Attribute { public string Choices {get;set;} public DebugInputKind Input {get;set;} }
 public struct DebugResult { public static DebugResult Success() => default; }
 public struct DebugChoice<T> { public DebugChoice(string s,T value) {} }
 public sealed class DebugPreference<T> { public void BindGenerated(string s) {} }
 public sealed class DebugInput<T> { public UnityEngine.UIElements.VisualElement Element; public T Value; }
 public static class DebugWidgets {
  public static DebugInput<T> Input<T>(string l,string k,System.Func<System.Collections.Generic.IReadOnlyList<DebugChoice<T>>> c,bool p,DebugInputKind input=DebugInputKind.Auto) => null;
  public static UnityEngine.UIElements.VisualElement Action(string l,string k,System.Func<System.Threading.Tasks.Task<DebugResult>> a,System.Func<DebugResult> r,string c,bool p) => null;
  public static UnityEngine.UIElements.VisualElement Option<T>(string l,System.Func<T> g,System.Action<T> s,System.Func<DebugResult> a,System.Func<System.Collections.Generic.IReadOnlyList<DebugChoice<T>>> c,float? min,float? max,bool p,DebugInputKind input=DebugInputKind.Auto) => null;
 }
 public static class DebugCatalog { public static void RegisterGenerated(string k,string l,string s,string kind,System.Func<bool,UnityEngine.UIElements.VisualElement> f,System.Func<DebugResult> a,string availabilitySource,string category) {} }
}";
    private static int checks;
    private static string compilationErrors;
    private static int Main() {
        try { RunChecks(); return 0; }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }

        static void RunChecks() {
            SetupActionChecks.Run();
            ApplyContractChecks.Run("Debug", new[] { "Apply flags and tools" });
            Good("private static void A() {}", "[DebugAction(\"A\")]");
            Good("private static DebugResult A(int i,bool b,float f,string s,Mode m) => default; enum Mode { A,B }", "[DebugAction(\"A\")]");
            Good("private static System.Threading.Tasks.Task A() => null;", "[DebugAction(\"A\")]");
            Good("private static System.Threading.Tasks.Task<DebugResult> A() => null;", "[DebugAction(\"A\")]");
            foreach (var type in new[] { "bool", "int", "float", "string", "Mode" }) Good("private static " + type + " A {get;set;} enum Mode { A,B }", "[DebugOption(\"A\")]");
            Good("private static string A => \"value\";", "[DebugOption(\"A\")]");
            Good("private static Mode @event { get; set; } enum Mode { @class, Other }", "[DebugOption(\"Escaped\")]");
            Good("private static UnityEngine.UIElements.VisualElement A() => null;", "[DebugElement(\"A\")]");
            Good("private static int A {get;set;} private static System.Collections.Generic.IReadOnlyList<DebugChoice<int>> Choices() => null;", "[DebugOption(\"A\",Choices=nameof(Choices))]");
            Good("private static void A() {} private static DebugResult Ready() => default;", "[DebugAction(\"A\",Availability=nameof(Ready))]");
            InputKindChecks();
            Bad("private void A() {}", "static partial class", "partial class");
            Bad("private static int A() => 0;");
            Bad("private static async void A() { await System.Threading.Tasks.Task.Yield(); }");
            Bad("private static void A(object value) {}");
            Bad("private static void A<T>() {}");
            Bad("private static void A() {} private static void A(int x) {}");
            Bad("private static void A() {}", "Availability=nameof(BadReady)", "private static bool BadReady()=>true;");
            var symbols = new[] { "DEBUG_BUILD_TESTER", "DEBUG_BUILD_MARKETING", "DEBUG_TOOLS", "DEBUG_REQUEST_ADAPTER" };
            Check(Run("Consumer", "", symbols).Diagnostics.Any(d => d.Id is "DBG001"), "Conflicting symbols rejected");
            Check(Run("Consumer", "", new[] { "DEBUG_BUILD_TESTER", "DEBUG_TOOLS" }).Diagnostics.Any(d => d.Id is "DBG001"), "Missing adapter marker rejected");
            var linked = Run("Consumer", "using RiseOn.Debug; [assembly: UnityEngine.Scripting.AlwaysLinkAssembly] static partial class ExistingLink { [DebugAction(\"A\")] static void A() {} }", new[] { "UNITY_EDITOR" });
            Check(string.IsNullOrEmpty(compilationErrors), "Existing AlwaysLinkAssembly must compile: " + compilationErrors);
            var alias = Run("Consumer", "using ResultAlias = RiseOn.Debug.DebugResult; using RiseOn.Debug; static partial class Fixture { [DebugAction(\"A\")] static ResultAlias A() => default; }", new[] { "UNITY_EDITOR" });
            Check(!alias.Diagnostics.Any(d => d.Severity is DiagnosticSeverity.Error), "Type aliases preserve Debug action semantics");
            Check(string.IsNullOrEmpty(compilationErrors), "Aliased Debug output compiles: " + compilationErrors);
            Check(!linked.GeneratedTrees.Any(t => t.ToString().Trim() is "[assembly: global::UnityEngine.Scripting.AlwaysLinkAssembly]"), "Do not duplicate an owner's link attribute");
            Check(linked.GeneratedTrees.Any(t => t.ToString().Contains("DebugWidgets.Action(\"A\", \"Consumer:ExistingLink.A\"")), "Actions carry the registered stable member key into execution");
            var category = Run("Consumer", "using RiseOn.Debug; static partial class Fixture { [DebugAction(\"Reset progress\", Category=\"Friendly Pack\")] static void Reset() {} }", new[] { "UNITY_EDITOR" });
            Check(category.GeneratedTrees.Any(t => t.ToString().Contains("\"Friendly Pack\"")), "Category metadata is independent from caption");
            Check(string.IsNullOrEmpty(compilationErrors), "Category output compiles: " + compilationErrors);
            foreach (var symbolsForCategory in new[] { new[] { "UNITY_EDITOR" }, new[] { "DEBUG_TOOLS", "DEBUG_BUILD_TESTER", "DEBUG_REQUEST_ADAPTER" } }) {
                var automatic = Run("Technical.Assembly", "using RiseOn.Debug; static partial class Fixture { [DebugAction(\"Reset progress\")] static void Reset() {} }", symbolsForCategory, new FileInput("Technical.Assembly.UnityAdditionalFile.txt", "Z:/NoProjectOrLibrary"));
                Check(!automatic.Diagnostics.Any(), "Automatic categories do not read Unity files during generation");
                Check(string.IsNullOrEmpty(compilationErrors), "Automatic category registration compiles: " + compilationErrors);
                Check(automatic.GeneratedTrees.Any(t => t.ToString().Contains(", null, null);")), "Automatic category is resolved by Editor and persisted for Player");
            }
            Check(Run("Consumer", "using RiseOn.Debug; static partial class Fixture { [DebugAction(\"Reset\", Category=\" \")] static void Reset() {} }", new[] { "UNITY_EDITOR" }).Diagnostics.Any(d => d.Id is "DBG001"), "Explicit blank category is rejected");
            foreach (var pair in new[] { (Array.Empty<string>(), "Final", "false"), (new[] { "DEBUG_BUILD_TESTER", "DEBUG_TOOLS", "DEBUG_REQUEST_ADAPTER" }, "Tester", "true"), (new[] { "DEBUG_BUILD_MARKETING", "DEBUG_TOOLS", "DEBUG_REQUEST_ADAPTER" }, "Marketing", "false"), (new[] { "UNITY_EDITOR" }, "Marketing", "false") }) {
                var result = Run("RiseOn.Debug", "", pair.Item1, new FileInput("Debug.RiseOnDebugGenerator.additionalfile", "V|1\nH|hash\nF|7|Flag|0|1|0|type\n"), new FileInput("DebugPlay.RiseOnDebugGenerator.additionalfile", "P|2"));
                var text = string.Join("\n", result.GeneratedTrees.Select(t => t.ToString()));
                Check(text.Contains("BuildType = DebugBuildType." + pair.Item2) && text.Contains("Flag = " + pair.Item3) && text.Contains("Flag = 7"), "Compiled contract " + pair.Item2);
            }
            Console.WriteLine("Generator checks passed: " + checks);

            static void InputKindChecks() {
                foreach (var value in new[] { ("int", "Auto,Digits,Integer"), ("float", "Auto,Decimal"), ("string", "Auto,Text,Digits"), ("bool", "Auto"), ("Mode", "Auto") }) {
                    foreach (var kind in new[] { "Auto", "Text", "Digits", "Integer", "Decimal", "(DebugInputKind)99", "(DebugInputKind)(-1)" }) {
                        var expression = kind.StartsWith("(", StringComparison.Ordinal) ? kind : "DebugInputKind." + kind;
                        var valid = value.Item2.Split(',').Contains(kind);
                        var option = "[DebugOption(\"Value\",Input=" + expression + ")] static " + value.Item1 + " Value {get;set;}";
                        var parameter = "[DebugAction(\"Run\")] static void Run([DebugParameter(Input=" + expression + ")] " + value.Item1 + " value) {}";
                        foreach (var member in new[] { option, parameter }) AssertInput(member + " enum Mode { A, B }", valid, valid ? kind : null);
                    }
                }
                foreach (var kind in new[] { "Auto", "Digits" }) {
                    var valid = kind == "Auto";
                    var input = "Input=DebugInputKind." + kind;
                    AssertInput("[DebugOption(\"Value\",Choices=nameof(Choices)," + input + ")] static int Value {get;set;} static System.Collections.Generic.IReadOnlyList<DebugChoice<int>> Choices() => null;", valid, valid ? kind : null);
                    AssertInput("[DebugAction(\"Run\")] static void Run([DebugParameter(Choices=nameof(Choices)," + input + ")] int value) {} static System.Collections.Generic.IReadOnlyList<DebugChoice<int>> Choices() => null;", valid, valid ? kind : null);
                    AssertInput("[DebugOption(\"Value\"," + input + ")] static int Value => 5;", valid, valid ? kind : null);
                    AssertInput("[DebugOption(\"Value\"," + input + "),Sirenix.OdinInspector.PropertyRange(0,10)] static int Value {get;set;}", valid, valid ? kind : null);
                }
                AssertInput("[DebugOption(\"Value\",Input=DebugInputKind.Decimal),Sirenix.OdinInspector.PropertyRange(0,10)] static float Value {get;set;}", false);
                AssertInput("[DebugOption(\"Value\",Input=DebugInputKind.Text)] static string Value => \"read only\";", false);
                AssertInput("[DebugOption(\"Value\",Input=DebugInputKind.Text,Choices=nameof(Choices))] static string Value {get;set;} static System.Collections.Generic.IReadOnlyList<DebugChoice<string>> Choices() => null;", false);
                AssertInput("[DebugAction(\"Run\")] static void Run(int value) {}", true, "Auto");
                AssertInput("[DebugOption(\"Value\")] static string Value {get;set;}", true, "Auto");

                static void AssertInput(string member, bool valid, string emitted = null) {
                    var result = Run("Consumer", "using RiseOn.Debug; static partial class Fixture { " + member + " }", new[] { "UNITY_EDITOR" });
                    Check(result.Diagnostics.Any(d => d.Id is "DBG001") != valid, "Input kind validation: " + member);
                    Check(string.IsNullOrEmpty(compilationErrors), "Input kind generated compilation: " + compilationErrors);
                    if (emitted != null) Check(result.GeneratedTrees.Any(t => t.ToString().Contains(", preview, global::RiseOn.Debug.DebugInputKind." + emitted + ");")), "Input kind emitted after preview: " + emitted);
                }
            }

            static void Good(string member, string attribute) {
                var result = Run("Consumer", "using RiseOn.Debug; static partial class Fixture { " + attribute + member + " }", new[] { "UNITY_EDITOR" });
                Check(!result.Diagnostics.Any(d => d.Severity is DiagnosticSeverity.Error), "Valid declaration");
                Check(string.IsNullOrEmpty(compilationErrors), "Generated compilation: " + compilationErrors);
                Check(result.GeneratedTrees.Any(t => t.ToString().Contains("__DebugRegister")), "Registration emitted");
            }
            static void Bad(string member, string find = null, string replace = null) {
                var code = "using RiseOn.Debug; static partial class Fixture { [DebugAction(\"A\")]" + member + " }";
                if (find is "Availability=nameof(BadReady)") code = code.Replace("[DebugAction(\"A\")]", "[DebugAction(\"A\",Availability=nameof(BadReady))]").Replace(" }", replace + " }");
                else if (find != null) code = code.Replace(find, replace);
                Check(Run("Consumer", code, new[] { "UNITY_EDITOR" }).Diagnostics.Any(d => d.Id is "DBG001"), "Invalid declaration rejected");
            }
        }
    }

    private static GeneratorDriverRunResult Run(string name, string code, string[] symbols, params AdditionalText[] inputs) {
        var parse = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: symbols);
        var refs = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create(name, new[] { CSharpSyntaxTree.ParseText(Stub, parse), CSharpSyntaxTree.ParseText(code, parse, path: inputs.OfType<SourcePath>().FirstOrDefault()?.Path ?? "") }, refs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var driver = CSharpGeneratorDriver.Create(new[] { new DebugGenerator() }, inputs, parse);
        var executed = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        compilationErrors = string.Join("\n", output.GetDiagnostics().Where(d => d.Severity is DiagnosticSeverity.Error));
        return executed.GetRunResult();
    }
    private static void Check(bool result, string label) { if (!result) throw new InvalidOperationException(label); ++checks; }
    private sealed class SourcePath : AdditionalText {
        internal SourcePath(string path) { Path = path; }
        public override string Path { get; }
        public override SourceText GetText(System.Threading.CancellationToken cancellationToken = default) { return SourceText.From(""); }
    }
    private sealed class FileInput : AdditionalText {
        private readonly string text;
        internal FileInput(string path, string text) { Path = path; this.text = text; }
        public override string Path { get; }
        public override SourceText GetText(System.Threading.CancellationToken cancellationToken = default) { return SourceText.From(text); }
    }
}