using NUnit.Framework;
using RiseOn.Debug.Editor;
namespace RiseOn.Debug.Tests {
    public sealed class DebugRequestTests {
        [Test] public void RequestReadIsScopedAndDefaultsToFinal() {
            var previous = DebugBuild.activeRequest;
            try {
                DebugBuild.activeRequest = null;
                Assert.That(DebugBuild.CurrentType, Is.EqualTo(DebugBuildType.Final));
                foreach (var type in new[] { DebugBuildType.Final, DebugBuildType.Tester, DebugBuildType.Marketing }) {
                    DebugBuild.activeRequest = new DebugBuild.Request { type = type };
                    Assert.That(DebugBuild.CurrentType, Is.EqualTo(type));
                }
                DebugBuild.activeRequest = null;
                Assert.That(DebugBuild.CurrentType, Is.EqualTo(DebugBuildType.Final));
            } finally { DebugBuild.activeRequest = previous; }
        }
    }
}