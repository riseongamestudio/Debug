using System;
using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using RiseOn.Debug.Editor;
using UnityEngine;

namespace RiseOn.Debug.Tests {
    internal sealed class DebugLinkerTests {
        private static string AssemblyPath(Type type) {
#if UNITY_6000_7_OR_NEWER
            return type.Assembly.GetLoadedAssemblyPath();
#else
            return type.Assembly.Location;
#endif
        }
        [Test] public void FinalDoesNotReadTheReportOrCreateRoots() {
            var active = DebugBuild.activeRequest;
            try {
                DebugBuild.activeRequest = new DebugBuild.Request { type = DebugBuildType.Final };
                Assert.That(new DebugLinker().GenerateAdditionalLinkXmlFile(null, null), Is.Null);
            } finally { DebugBuild.activeRequest = active; }
        }

        [Test] public void NoInputsOrUnrelatedAssemblyProduceNoRoots() {
            Assert.That(DebugLinker.Describe(Array.Empty<string>()), Is.Null);
            Assert.That(DebugLinker.Describe(new[] { AssemblyPath(typeof(DebugLinker)) }), Is.Null);
        }

        [Test] public void DuplicateInputsKeepOneExactGeneratedRootAndIgnoreLookalikes() {
            var file = AssemblyPath(typeof(DebugLinkerTests));
            var xml = DebugLinker.Describe(new[] { file, file });
            Assert.That(xml, Is.EqualTo(DebugLinker.Describe(new[] { file })));
            var assembly = XElement.Parse(xml).Elements("assembly").Single();
            Assert.That((string)assembly.Attribute("fullname"), Is.EqualTo(typeof(DebugLinkerTests).Assembly.GetName().Name));
            var types = assembly.Elements("type").ToArray();
            Assert.That(types.Select(type => (string)type.Attribute("fullname")), Does.Not.Contain(typeof(DebugLinkerLookalike).FullName));
            var root = types.Single(type => (string)type.Attribute("fullname") == typeof(DebugLinkerPreference).FullName);
            Assert.That((string)root.Attribute("preserve"), Is.EqualTo("nothing"));
            Assert.That((string)root.Elements("method").Single().Attribute("signature"), Is.EqualTo("System.Void __DebugRegister()"));
        }
    }

    internal static partial class DebugLinkerPreference {
        internal static readonly DebugPreference<int> Value = new(0);
    }

    internal static class DebugLinkerLookalike {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void __DebugRegister() { }
    }
}