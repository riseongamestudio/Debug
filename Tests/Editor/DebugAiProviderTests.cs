using System;
using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using RiseOn.Debug.Editor;
using UnityEditor;

namespace RiseOn.Debug.Tests {
    public sealed class DebugAiProviderTests {
        [TestCase("Flag IDs must be positive and unique.", "flag-ids")]
        [TestCase("Flag keys must be unique.", "flag-keys")]
        [TestCase("Unsupported Debug settings version.", "settings-version")]
        [TestCase("Log entries/text/per-entry budgets are invalid.", "log-budget")]
        [TestCase("Stats interval must be positive and finite.", "stats-interval")]
        public void ExactDiagnosticPolicy(string message, string rule) {
            var d = DebugIssueProvider.Project(new[] { message }).Single();
            Assert.That(d.ruleId, Is.EqualTo("debug." + rule));
            Assert.That(d.message, Is.EqualTo(message));
            AssertSafe(d);
        }
        [TestCase("Invalid C# flag key: PRIVATE_KEY", "flag-key")]
        [TestCase("Debug tool assets must be outside Resources/StreamingAssets/preloaded assets: PRIVATE_KEY", "tool-asset-location")]
        [TestCase("PRIVATE_KEY: root: unsupported runtime proposition Secret.Type", "configuration-invalid")]
        public void PrivateTextIsOpaque(string message, string rule) {
            var d = DebugIssueProvider.Project(new[] { message }).Single();
            Assert.That(d.ruleId, Is.EqualTo("debug." + rule));
            Assert.That(d.subject, Is.EqualTo("diagnostic-0"));
            Assert.That(d.id + d.message + d.subject, Does.Not.Contain("PRIVATE_KEY"));
            Assert.That(d.message, Does.Not.Contain("Secret.Type"));
            AssertSafe(d);
        }
        [Test] public void DuplicateUnionAndStablePreview() {
            var input = new[] { "Invalid C# flag key: a", "Invalid C# flag key: b", "Invalid C# flag key: a" };
            var first = DebugIssueProvider.Project(input);
            var second = DebugIssueProvider.Project(input);
            Assert.That(first.Length, Is.EqualTo(2));
            Assert.That(first.Select(x => x.id), Is.EqualTo(second.Select(x => x.id)));
            Assert.That(input[0], Is.EqualTo("Invalid C# flag key: a"));
            foreach (var d in first) AssertSafe(d);
        }
        [Test] public void EmptyAndUnknownMessagesRemainSafe() {
            Assert.That(DebugIssueProvider.Project(Array.Empty<string>()), Is.Empty);
            var d = DebugIssueProvider.Project(new[] { "private exception /absolute/path" }).Single();
            Assert.That(d.message, Does.Not.Contain("exception")); AssertSafe(d);
        }
        [Test] public void ValidatorHasNoPlayHooks() {
            Assert.That(typeof(DebugValidation).GetCustomAttributes(typeof(InitializeOnLoadAttribute), false), Is.Empty);
            Assert.That(typeof(DebugValidation).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Select(x => x.FieldType.FullName), Does.Not.Contain(typeof(Action).FullName));
        }
        [Test, Category("UnityRequired")] public void NativeValidatorAndProviderRepeatWithoutAuthoringChanges() {
            var settings = UnityEngine.ScriptableObject.CreateInstance<DebugProjectSettings>();
            try {
                settings.flags.Add(new DebugFlag { id = 0, key = "private invalid" });
                var before = UnityEditor.EditorJsonUtility.ToJson(settings);
                var original = DebugValidation.Issues(settings);
                var projected = DebugIssueProvider.Project(original);
                Assert.That(original, Is.EqualTo(DebugValidation.Issues(settings)));
                Assert.That(projected.Length, Is.EqualTo(original.Distinct().Count()));
                Assert.That(UnityEditor.EditorJsonUtility.ToJson(settings), Is.EqualTo(before));
                Assert.That(projected.All(x => x.fixes.Count == 0 && x.edit == null), Is.True);
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
        [Test] public void CandidateSubstitutionAndMultiplicityArePrivate() {
            var a = DebugIssueProvider.Project(new[] { "Invalid C# flag key: secretA" });
            var b = DebugIssueProvider.Project(new[] { "Invalid C# flag key: secretB" });
            Assert.That(a[0].id, Is.EqualTo(b[0].id)); Assert.That(a[0].subject, Is.EqualTo("diagnostic-0"));
            Assert.That(DebugIssueProvider.Project(new[] { "Invalid C# flag key: secretA", "Invalid C# flag key: secretB", "Invalid C# flag key: secretA" }).Length, Is.EqualTo(2));
        }
        [Test] public void UnavailableValidationIsNotReportedAsACompletedInspection() {
            var e = Assert.Throws<InvalidOperationException>(() => DebugIssueProvider.CollectSafely(
                () => throw new Exception("PRIVATE ASSET")));
            Assert.That(e.InnerException, Is.Null);
            Assert.That(e.Message, Does.Not.Contain("PRIVATE"));
        }
        [TestCase(19999)] [TestCase(30000)]
        public void SortingOrderDiagnosticTargetsTheSameFieldInSettingsAndPublicInspection(int order) {
            var settings = UnityEngine.ScriptableObject.CreateInstance<DebugProjectSettings>();
            try {
                settings.tools.sortingOrder = order;
                var message = settings.tools.Validate().Single(m => m.StartsWith("Debug sorting order", StringComparison.Ordinal));
                Assert.That(message, Is.EqualTo("Debug sorting order must be 20000–29999."));
                Assert.That(DebugSettingsProvider.IssuePath(settings, message), Is.EqualTo("tools.sortingOrder"));
                Assert.That(DebugIssueProvider.Project(new[] { message }).Single().ruleId, Is.EqualTo("debug.sorting-order"));
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
        private static void AssertSafe(IssueDescriptor d) {
            Assert.That(d.blocking, Is.True); Assert.That(d.severity, Is.EqualTo(IssueSeverity.Error));
            Assert.That(d.target, Is.EqualTo("all")); Assert.That(d.scope, Is.EqualTo("build"));
            Assert.That(d.fixes, Is.Empty); Assert.That(d.edit, Is.Null);
        }
    }
}