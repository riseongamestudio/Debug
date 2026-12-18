using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.UnityLinker;
using UnityEngine;

namespace RiseOn.Debug.Editor {
    internal sealed class DebugLinker : IUnityLinkerProcessor {
        private const string Tools = "RiseOn.Debug.Tools";
        private const string Hook = "__DebugRegister";
        public int callbackOrder => 0;

        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data) {
            if (DebugBuild.CurrentType is DebugBuildType.Final) return null;
            // Bee can supply player assemblies outside the staging inputDirectory.
            // Use this build's managed inputs, never a cache scan or loaded Editor assemblies.
            var files = report.GetFiles().Where(file => file.role == CommonRoles.managedLibrary || file.role == CommonRoles.dependentManagedLibrary)
                .Select(file => file.path).Where(path => string.Equals(Path.GetExtension(path), ".dll", StringComparison.OrdinalIgnoreCase));
            var xml = Describe(files);
            if (xml == null) return null;
            var path = Path.GetFullPath("Library/RiseOn.Debug/link.xml");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, xml);
            return path;
        }

        internal static string Describe(IEnumerable<string> files) {
            var roots = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
            foreach (var file in files.Select(Path.GetFullPath).Distinct(StringComparer.Ordinal)) {
                using var assembly = AssemblyDefinition.ReadAssembly(file);
                var module = assembly.MainModule;
                if (!module.AssemblyReferences.Any(reference => reference.Name == Tools)) continue;
                foreach (var type in module.Types) {
                    if (!type.IsAbstract || !type.IsSealed || type.HasGenericParameters || !type.Methods.Any(IsHook)) continue;
                    if (!roots.TryGetValue(assembly.Name.Name, out var names)) roots.Add(assembly.Name.Name, names = new SortedSet<string>(StringComparer.Ordinal));
                    names.Add(type.FullName);
                }
            }
            if (roots.Count == 0) return null;
            return new XElement("linker", roots.Select(pair =>
                new XElement("assembly", new XAttribute("fullname", pair.Key), pair.Value.Select(name =>
                    new XElement("type", new XAttribute("fullname", name), new XAttribute("preserve", "nothing"),
                        new XElement("method", new XAttribute("signature", "System.Void " + Hook + "()"))))))).ToString();
        }

        private static bool IsHook(MethodDefinition method) {
            if (method.Name != Hook || !method.IsPrivate || !method.IsStatic || method.HasGenericParameters ||
                method.HasParameters || method.ReturnType.MetadataType != MetadataType.Void || !method.HasBody) return false;
            if (!method.CustomAttributes.Any(IsInitializer)) return false;
            foreach (var instruction in method.Body.Instructions) {
                if (instruction.OpCode.Code is not (Code.Call or Code.Callvirt) || instruction.Operand is not MethodReference call ||
                    call.DeclaringType.Scope.Name != Tools || call.ReturnType.MetadataType != MetadataType.Void) continue;
                if (!call.HasThis && call.DeclaringType.FullName == "RiseOn.Debug.DebugCatalog" && call.Name == "RegisterGenerated" && call.Parameters.Count == 8) return true;
                if (call.HasThis && call.DeclaringType.GetElementType().FullName == "RiseOn.Debug.DebugPreference`1" &&
                    call.Name == "BindGenerated" && call.Parameters.Count == 1 && call.Parameters[0].ParameterType.MetadataType == MetadataType.String) return true;
            }
            return false;
        }

        private static bool IsInitializer(CustomAttribute attribute) {
            if (attribute.AttributeType.FullName != "UnityEngine.RuntimeInitializeOnLoadMethodAttribute" ||
                (attribute.AttributeType.Scope.Name != "UnityEngine.CoreModule" && attribute.AttributeType.Scope.Name != "UnityEngine.ScriptingModule") ||
                attribute.Constructor.Parameters.Count != 1 ||
                attribute.Constructor.Parameters[0].ParameterType.FullName != "UnityEngine.RuntimeInitializeLoadType") return false;
            // The enum is serialized as Int32 after the custom-attribute prolog.
            // Reading the blob avoids resolving player references through the Editor.
            var blob = attribute.GetBlob();
            return blob.Length == 8 && blob[0] == 1 && blob[1] == 0 && blob[2] == (byte)RuntimeInitializeLoadType.AfterAssembliesLoaded &&
                blob[3] == 0 && blob[4] == 0 && blob[5] == 0 && blob[6] == 0 && blob[7] == 0;
        }
    }
}