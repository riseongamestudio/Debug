using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace RiseOn.Debug.Generator {
    [Generator]
    public sealed class DebugGenerator : ISourceGenerator {
        private static readonly DiagnosticDescriptor invalid = new("DBG001", "Invalid Debug declaration", "{0}", "Debug", DiagnosticSeverity.Error, true);
        public void Initialize(GeneratorInitializationContext context) { }
        public void Execute(GeneratorExecutionContext context) {
            var compilation = context.Compilation;
            var symbols = new HashSet<string>(compilation.SyntaxTrees.SelectMany(t => ((CSharpParseOptions)t.Options).PreprocessorSymbolNames));
            var tester = symbols.Contains("DEBUG_BUILD_TESTER");
            var marketing = symbols.Contains("DEBUG_BUILD_MARKETING");
            var editor = symbols.Contains("UNITY_EDITOR");
            if (tester && marketing || !editor && symbols.Contains("DEBUG_TOOLS") != (tester || marketing)) Error(null, "Reserved Debug symbols conflict. Use DebugBuild.BuildPlayer.");
            if (!editor && (tester || marketing) && !symbols.Contains("DEBUG_REQUEST_ADAPTER")) Error(null, "Non-Final compilation requires DebugBuild.BuildPlayer.");
            if (compilation.AssemblyName is "RiseOn.Debug") Contract();
            if (compilation.AssemblyName is "RiseOn.Debug.Tools") {
                var input = context.AdditionalFiles.FirstOrDefault(f => Path.GetFileName(f.Path) is "Debug.RiseOnDebugGenerator.additionalfile");
                var data = input?.GetText(context.CancellationToken)?.ToString().Split('\n').FirstOrDefault(l => l.StartsWith("D|", StringComparison.Ordinal))?.Substring(2).TrimEnd('\r');
                context.AddSource("Debug.Tools.g.cs", SourceText.From("namespace RiseOn.Debug { internal static class DebugToolDefaults { internal static DebugToolsConfig Create() { return " + (data == null ? "new DebugToolsConfig()" : "global::UnityEngine.JsonUtility.FromJson<DebugToolsConfig>(" + Quote(data) + ")") + "; } } }", Encoding.UTF8));
            }
            var actionAttribute = compilation.GetTypeByMetadataName("RiseOn.Debug.DebugActionAttribute");
            var optionAttribute = compilation.GetTypeByMetadataName("RiseOn.Debug.DebugOptionAttribute");
            var elementAttribute = compilation.GetTypeByMetadataName("RiseOn.Debug.DebugElementAttribute");
            var parameterAttribute = compilation.GetTypeByMetadataName("RiseOn.Debug.DebugParameterAttribute");
            var preferenceType = compilation.GetTypeByMetadataName("RiseOn.Debug.DebugPreference`1");
            var debugResult = compilation.GetTypeByMetadataName("RiseOn.Debug.DebugResult");
            var visualElement = compilation.GetTypeByMetadataName("UnityEngine.UIElements.VisualElement");
            var taskType = compilation.GetTypeByMetadataName("System.Threading.Tasks.Task");
            var taskOf = compilation.GetTypeByMetadataName("System.Threading.Tasks.Task`1");
            var debugChoice = compilation.GetTypeByMetadataName("RiseOn.Debug.DebugChoice`1");
            var readOnlyList = compilation.GetTypeByMetadataName("System.Collections.Generic.IReadOnlyList`1");
            if (actionAttribute == null || optionAttribute == null || elementAttribute == null || preferenceType == null || debugResult == null || visualElement == null || taskType == null || taskOf == null || debugChoice == null || readOnlyList == null) return;
            var types = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            foreach (var tree in compilation.SyntaxTrees) {
                var model = compilation.GetSemanticModel(tree);
                foreach (var syntax in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()) {
                    if (model.GetDeclaredSymbol(syntax) is INamedTypeSymbol type) types.Add(type);
                }
            }
            foreach (var type in types.OrderBy(t => t.ToDisplayString(), StringComparer.Ordinal)) {
                var members = type.GetMembers().Select(m => (member: m, attribute: m.GetAttributes().FirstOrDefault(a => IsAttribute(a, actionAttribute) || IsAttribute(a, optionAttribute) || IsAttribute(a, elementAttribute)))).Where(m => m.attribute != null).ToArray();
                var preferences = type.GetMembers().OfType<IFieldSymbol>().Where(f => f.Type is INamedTypeSymbol named && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, preferenceType)).ToArray();
                if (members.Length is 0 && preferences.Length is 0) continue;
                if (!editor && !symbols.Contains("DEBUG_TOOLS")) { Error(type, "Move Debug declarations into an assembly gated by UNITY_EDITOR || DEBUG_TOOLS."); continue; }
                if (!type.IsStatic || type.Arity > 0 || type.ContainingType != null || type.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is not TypeDeclarationSyntax s || !s.Modifiers.Any(SyntaxKind.PartialKeyword))) { Error(type, "Debug declarations require a top-level nongeneric static partial class."); continue; }
                var source = new StringBuilder("// <auto-generated/>\n");
                if (!type.ContainingNamespace.IsGlobalNamespace) source.AppendLine("namespace " + type.ContainingNamespace.ToDisplayString() + " {");
                source.AppendLine("partial class " + Escape(type.Name) + " {");
                var registrations = new List<string>();
                foreach (var preference in preferences) {
                    var value = ((INamedTypeSymbol)preference.Type).TypeArguments[0];
                    if (!preference.IsStatic || !Supported(value)) { Error(preference, "DebugPreference requires a static bool/int/float/string/enum field."); continue; }
                    registrations.Add(Escape(preference.Name) + ".BindGenerated(" + Quote(compilation.AssemblyName + ":" + type.ToDisplayString() + "." + preference.Name + ":" + value.ToDisplayString()) + ");");
                }
                var index = 0;
                foreach (var item in members) {
                    var member = item.member;
                    var attribute = item.attribute;
                    var key = compilation.AssemblyName + ":" + type.ToDisplayString() + "." + member.Name;
                    var label = attribute.ConstructorArguments.FirstOrDefault().Value as string;
                    var kind = attribute.AttributeClass.Name;
                    if (string.IsNullOrWhiteSpace(label) || !member.IsStatic || type.GetMembers(member.Name).Length is not 1) { Error(member, "Use a nonempty label, static member, and unique member name (no overloads)."); continue; }
                    var selectedCategory = Named(attribute, "Category");
                    if (selectedCategory != null && string.IsNullOrWhiteSpace(selectedCategory)) { Error(member, "Category must be a nonempty display name."); continue; }
                    var availabilityName = Named(attribute, "Availability");
                    var availability = "null";
                    if (availabilityName != null) {
                        if (!Provider(availabilityName, debugResult, out var call)) { Error(member, "Availability must name a parameterless static method returning DebugResult."); continue; }
                        availability = "() => " + call;
                    }
                    var factory = "__DebugCreate" + index++;
                    var body = new StringBuilder("private static global::UnityEngine.UIElements.VisualElement " + factory + "(bool preview) {\n");
                    if (kind is "DebugActionAttribute" && member is IMethodSymbol method && method.Arity is 0 && method.Parameters.All(p => p.RefKind is RefKind.None && Supported(p.Type))) {
                        if (method.IsAsync && method.ReturnsVoid) { Error(member, "Async actions must return Task or Task<DebugResult>; async void cannot report completion."); continue; }
                        var returnType = method.ReturnType;
                        if (!method.ReturnsVoid && !SymbolEqualityComparer.Default.Equals(returnType, debugResult) && !SymbolEqualityComparer.Default.Equals(returnType, taskType) && !SymbolEqualityComparer.Default.Equals(returnType, taskOf.Construct(debugResult))) { Error(member, "Actions return void, DebugResult, Task, or Task<DebugResult>."); continue; }
                        body.AppendLine("var form = new global::UnityEngine.UIElements.VisualElement();");
                        var args = new List<string>();
                        var bad = false;
                        foreach (var parameter in method.Parameters) {
                            var attr = parameter.GetAttributes().FirstOrDefault(a => IsAttribute(a, parameterAttribute));
                            var choices = Choices(parameter.Type, attr == null ? null : Named(attr, "Choices"), member);
                            if (choices == null) { bad = true; break; }
                            var input = InputKind(parameter.Type, attr, parameter, choices != "null");
                            if (input == null) { bad = true; break; }
                            var name = "input" + args.Count;
                            var schema = key + ":" + string.Join(",", method.Parameters.Select(p => p.Name + ":" + p.Type.ToDisplayString()));
                            body.AppendLine("var " + name + " = global::RiseOn.Debug.DebugWidgets.Input<" + Full(parameter.Type) + ">(" + Quote(parameter.Name) + ", " + Quote(schema + ":" + parameter.Name) + ", " + choices + ", preview, " + input + ");");
                            body.AppendLine("form.Add(" + name + ".Element);");
                            args.Add(name + ".Value");
                        }
                        if (bad) continue;
                        var invocation = Escape(member.Name) + "(" + string.Join(", ", args) + ")";
                        var result = method.ReturnsVoid ? invocation + "; return global::RiseOn.Debug.DebugResult.Success();" : SymbolEqualityComparer.Default.Equals(returnType, debugResult) ? "return " + invocation + ";" : SymbolEqualityComparer.Default.Equals(returnType, taskType) ? "await " + invocation + "; return global::RiseOn.Debug.DebugResult.Success();" : "return await " + invocation + ";";
                        var asyncKeyword = SymbolEqualityComparer.Default.Equals(returnType, taskType) || (returnType is INamedTypeSymbol namedReturn && SymbolEqualityComparer.Default.Equals(namedReturn.OriginalDefinition, taskOf)) ? "async " : "";
                        if (asyncKeyword.Length is 0) result = "return global::System.Threading.Tasks.Task.FromResult(((global::System.Func<global::RiseOn.Debug.DebugResult>)(() => { " + result + " }))());";
                        body.AppendLine("form.Add(global::RiseOn.Debug.DebugWidgets.Action(" + Quote(label) + ", " + Quote(key) + ", " + asyncKeyword + "() => { " + result + " }, " + availability + ", " + Quote(Named(attribute, "Confirmation")) + ", preview)); return form;");
                    } else if (kind is "DebugOptionAttribute" && member is IPropertySymbol property && property.Parameters.Length is 0 && property.GetMethod != null && Supported(property.Type)) {
                        if (property.SetMethod?.IsInitOnly is true) { Error(member, "Options require an ordinary setter or getter only, not init."); continue; }
                        var choices = Choices(property.Type, Named(attribute, "Choices"), member);
                        if (choices == null) continue;
                        var setter = property.SetMethod == null ? "null" : "value => " + Escape(member.Name) + " = value";
                        var propertyRange = compilation.GetTypeByMetadataName("Sirenix.OdinInspector.PropertyRangeAttribute");
                        var range = property.GetAttributes().FirstOrDefault(a => propertyRange != null && SymbolEqualityComparer.Default.Equals(a.AttributeClass, propertyRange));
                        var min = "null"; var max = "null";
                        if (range != null) {
                            if (range.ConstructorArguments.Length is not 2 || range.ConstructorArguments.Any(a => a.Value is not double && a.Value is not int && a.Value is not float) || property.Type.SpecialType is not (SpecialType.System_Int32 or SpecialType.System_Single)) { Error(member, "Numeric ranges require two constant bounds on int/float options."); continue; }
                            var lower = Convert.ToDouble(range.ConstructorArguments[0].Value); var upper = Convert.ToDouble(range.ConstructorArguments[1].Value);
                            if (double.IsNaN(lower) || double.IsInfinity(lower) || double.IsNaN(upper) || double.IsInfinity(upper)) { Error(member, "Numeric range bounds must be finite."); continue; }
                            min = Convert.ToDouble(range.ConstructorArguments[0].Value).ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "f";
                            max = Convert.ToDouble(range.ConstructorArguments[1].Value).ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "f";
                            if (Convert.ToDouble(range.ConstructorArguments[0].Value) > Convert.ToDouble(range.ConstructorArguments[1].Value)) { Error(member, "Range minimum exceeds maximum."); continue; }
                        }
                        var input = InputKind(property.Type, attribute, member, choices != "null" || range != null || property.SetMethod == null);
                        if (input == null) continue;
                        body.AppendLine("return global::RiseOn.Debug.DebugWidgets.Option<" + Full(property.Type) + ">(" + Quote(label) + ", () => " + Escape(member.Name) + ", " + setter + ", " + availability + ", " + choices + ", " + min + ", " + max + ", preview, " + input + ");");
                    } else if (kind is "DebugElementAttribute" && member is IMethodSymbol custom && custom.Arity is 0 && custom.Parameters.Length is 0 && SymbolEqualityComparer.Default.Equals(custom.ReturnType, visualElement)) {
                        body.AppendLine("return preview ? new global::UnityEngine.UIElements.Label(" + Quote(label + " (Play preview)") + ") : " + Escape(member.Name) + "();");
                    } else { Error(member, "Unsupported Debug member signature."); continue; }
                    body.AppendLine("}"); source.Append(body);
                    var widgetKind = member is IMethodSymbol form && kind is "DebugActionAttribute" && form.Parameters.Length > 0 ? "Form" : kind.Replace("Debug", "").Replace("Attribute", "");
                    registrations.Add("global::RiseOn.Debug.DebugCatalog.RegisterGenerated(" + Quote(key) + ", " + Quote(label) + ", " + Quote(compilation.AssemblyName) + ", " + Quote(widgetKind) + ", " + factory + ", " + availability + ", " + Quote(availabilityName) + ", " + Quote(selectedCategory) + ");");
                }
                source.AppendLine("[global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.AfterAssembliesLoaded)]\n#if UNITY_EDITOR\n[global::UnityEditor.InitializeOnLoadMethod]\n#endif\nprivate static void __DebugRegister() {");
                foreach (var registration in registrations) source.AppendLine(registration);
                source.AppendLine("} }");
                if (!type.ContainingNamespace.IsGlobalNamespace) source.AppendLine("}");
                context.AddSource(type.ToDisplayString().Replace('.', '_') + ".Debug.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));

                bool Provider(string name, ITypeSymbol result, out string call) {
                    call = "";
                    var candidates = type.GetMembers(name);
                    if (candidates.Length is not 1 || candidates[0] is not IMethodSymbol p || !p.IsStatic || p.Arity is not 0 || p.Parameters.Length is not 0 || !SymbolEqualityComparer.Default.Equals(p.ReturnType, result)) return false;
                    call = Escape(name) + "()"; return true;
                }
                string InputKind(ITypeSymbol value, AttributeData declaration, ISymbol member, bool nonTextWidget) {
                    var argument = declaration?.NamedArguments.FirstOrDefault(a => a.Key == "Input").Value;
                    var selected = argument?.Value == null ? 0 : argument.Value.Value is int number ? number : -1;
                    var names = new[] { "Auto", "Text", "Digits", "Integer", "Decimal" };
                    var allowed = selected == 0 || !nonTextWidget && (value.SpecialType switch {
                        SpecialType.System_Int32 => selected is 2 or 3,
                        SpecialType.System_Single => selected is 4,
                        SpecialType.System_String => selected is 1 or 2,
                        _ => false
                    });
                    if (selected < 0 || selected >= names.Length || !allowed) {
                        Error(member, "Input must match the value type: int Auto/Digits/Integer, float Auto/Decimal, string Auto/Text/Digits; bool, enum, Choices, range, and read-only widgets require Auto.");
                        return null;
                    }
                    return "global::RiseOn.Debug.DebugInputKind." + names[selected];
                }
                string Choices(ITypeSymbol value, string provider, ISymbol member) {
                    if (provider != null) {
                        var candidates = type.GetMembers(provider);
                        var expected = ((INamedTypeSymbol)readOnlyList).Construct(((INamedTypeSymbol)debugChoice).Construct(value));
                        if (!Provider(provider, expected, out var call)) { Error(member, "Choices must name a parameterless static method returning " + expected.ToDisplayString() + "."); return null; }
                        return "() => " + call;
                    }
                    if (value.TypeKind is not TypeKind.Enum) return "null";
                    return "() => new global::RiseOn.Debug.DebugChoice<" + Full(value) + ">[] { " + string.Join(", ", value.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue).Select(f => "new global::RiseOn.Debug.DebugChoice<" + Full(value) + ">(" + Quote(f.Name) + ", " + Full(value) + "." + Escape(f.Name) + ")")) + " }";
                }
            }

            void Error(ISymbol symbol, string message) { context.ReportDiagnostic(Diagnostic.Create(invalid, symbol?.Locations.FirstOrDefault(), (symbol == null ? "" : symbol.ToDisplayString() + ": ") + message)); }
            void Contract() {
                var files = context.AdditionalFiles.Where(f => Path.GetFileName(f.Path) is "Debug.RiseOnDebugGenerator.additionalfile").ToArray();
                if (files.Length > 1) Error(null, "Multiple Debug compiler inputs. Keep one generated input.");
                var lines = files.FirstOrDefault()?.GetText(context.CancellationToken)?.ToString().Split('\n').Select(l => l.TrimEnd('\r')).ToArray() ?? Array.Empty<string>();
                var playFile = context.AdditionalFiles.FirstOrDefault(f => Path.GetFileName(f.Path) is "DebugPlay.RiseOnDebugGenerator.additionalfile");
                var playText = playFile?.GetText(context.CancellationToken)?.ToString();
                var play = playText != null && playText.StartsWith("P|", StringComparison.Ordinal) && int.TryParse(playText.Substring(2).Trim(), out var selectedPlay) ? selectedPlay : 1;
                var hash = ""; var features = new[] { "111", "111" };
                var flags = new List<string[]>();
                foreach (var line in lines) {
                    var fields = line.Split('|');
                    if (fields[0] is "P" && fields.Length is 2) int.TryParse(fields[1], out play);
                    if (fields[0] is "H" && fields.Length is 2) hash = fields[1];
                    if (fields[0] is "T" && fields.Length is 3 && int.TryParse(fields[1], out var t) && t >= 1 && t <= 2) features[t - 1] = fields[2];
                    if (fields[0] is "F" && fields.Length is 7) flags.Add(fields);
                }
                var selected = editor ? play : tester ? 1 : marketing ? 2 : 0;
                var names = new[] { "Final", "Tester", "Marketing" };
                if (selected < 0 || selected > 2) { Error(null, "Invalid Editor Play input."); selected = 0; }
                var s = new StringBuilder("// <auto-generated/>\nnamespace RiseOn.Debug {\ninternal static class DebugCompiled {\n");
                s.AppendLine("internal const DebugBuildType BuildType = DebugBuildType." + names[selected] + ";\ninternal const string ConfigHash = " + Quote(hash) + ";");
                for (var i = 0; i < 3; ++i) s.AppendLine("internal const bool " + new[] { "Commands", "Console", "Performance" }[i] + " = " + (selected > 0 && features[selected - 1].Length is 3 && features[selected - 1][i] is '1' ? "true" : "false") + ";");
                s.AppendLine("}\npublic static class DebugFlags {");
                foreach (var f in flags) {
                    if (!SyntaxFacts.IsValidIdentifier(f[2]) || !int.TryParse(f[1], out _)) { Error(null, "Invalid generated flag key/id."); continue; }
                    s.AppendLine("// " + f[6] + " [Final/Tester/Marketing=" + f[3] + "/" + f[4] + "/" + f[5] + "]\npublic const bool " + f[2] + " = " + (f[3 + selected] is "1" ? "true" : "false") + ";");
                }
                s.AppendLine("}\npublic enum DebugFlagKey {");
                foreach (var f in flags) s.AppendLine(f[2] + " = " + f[1] + ",");
                s.AppendLine("}\ninternal static class DebugFlagLookup { internal static bool Read(DebugFlagKey key) { switch ((int)key) {");
                foreach (var f in flags) s.AppendLine("case " + f[1] + ": return DebugFlags." + f[2] + ";");
                s.AppendLine("default: throw new global::System.ArgumentOutOfRangeException(nameof(key), key, \"Debug flag was removed. Repair the component in Project Settings > RiseOn > Debug.\");\n} } } }");
                context.AddSource("Debug.Contract.g.cs", SourceText.From(s.ToString(), Encoding.UTF8));
            }

            static bool Supported(ITypeSymbol type) { return type.TypeKind is TypeKind.Enum || type.SpecialType is SpecialType.System_Boolean or SpecialType.System_Int32 or SpecialType.System_Single or SpecialType.System_String; }

            static bool IsAttribute(AttributeData attribute, INamedTypeSymbol type) { return attribute?.AttributeClass != null && SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, type); }

            static string Named(AttributeData attribute, string name) { return attribute.NamedArguments.FirstOrDefault(a => a.Key == name).Value.Value as string; }
        }

        private static string Full(ITypeSymbol type) { return type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat); }
        private static string Escape(string name) { return SyntaxFacts.GetKeywordKind(name) is not SyntaxKind.None ? "@" + name : name; }

        private static string Quote(string value) { return value == null ? "null" : SymbolDisplay.FormatLiteral(value, true); }
    }
}