using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Debug.Editor;
using RiseOn.Proposition;
using RiseOn.Serialization;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RiseOn.Debug.Tests {
    public class DebugTests {
        [Test] public void MissingCliArgumentMeansFinal() { Assert.That(DebugBuild.ParseArguments(new[] { "-batchmode" }), Is.EqualTo(DebugBuildType.Final)); }
        [TestCase("Final", DebugBuildType.Final)] [TestCase("Tester", DebugBuildType.Tester)] [TestCase("Marketing", DebugBuildType.Marketing)]
        public void CliParsesExactNames(string name, DebugBuildType type) { Assert.That(DebugBuild.ParseArguments(new[] { "-riseonBuildType", name }), Is.EqualTo(type)); }
        [TestCase("tester")] [TestCase("Staging")] [TestCase("1")] [TestCase("")]
        public void CliRejectsInvalidValue(string value) { Assert.Throws<ArgumentException>(() => DebugBuild.ParseArguments(new[] { "-riseonBuildType", value })); }
        [Test] public void CliRejectsMissingDuplicateAndMalformedArguments() {
            Assert.Throws<ArgumentException>(() => DebugBuild.ParseArguments(new[] { "-riseonBuildType" }));
            Assert.Throws<ArgumentException>(() => DebugBuild.ParseArguments(new[] { "-riseonBuildType", "Final", "-riseonBuildType", "Tester" }));
            Assert.Throws<ArgumentException>(() => DebugBuild.ParseArguments(new[] { "-riseonBuildType=Tester" }));
        }
        [TestCase(BuildOptions.Development)] [TestCase(BuildOptions.AllowDebugging)] [TestCase(BuildOptions.ConnectWithProfiler)] [TestCase(BuildOptions.EnableDeepProfilingSupport)]
        public void FinalRejectsInstrumentation(BuildOptions options) { Assert.Throws<UnityEditor.Build.BuildFailedException>(() => DebugBuild.ValidateInstrumentation(DebugBuildType.Final, options)); DebugBuild.ValidateInstrumentation(DebugBuildType.Tester, options); }
        [Test] public void ReservedExtraSymbolsAreNotSilentlyRemoved() { Assert.Throws<UnityEditor.Build.BuildFailedException>(() => DebugBuild.ValidateSymbols(new BuildPlayerOptions { target = BuildTarget.StandaloneWindows64, extraScriptingDefines = new[] { "DEBUG_TOOLS" } })); }
        [Test] public void ExplicitAdapterTypeCannotContradictCliRequest() {
            Assert.Throws<UnityEditor.Build.BuildFailedException>(() => DebugBuild.ValidateArguments(DebugBuildType.Tester, new[] { "-riseonBuildType", "Marketing" }));
            DebugBuild.ValidateArguments(DebugBuildType.Marketing, Array.Empty<string>());
        }

        [TestCase(DebugBuildType.Final)] [TestCase(DebugBuildType.Tester)] [TestCase(DebugBuildType.Marketing)]
        public void BuildTypeLeafUsesInputContext(DebugBuildType input) {
            var leaf = new BuildTypeIs { type = DebugBuildType.Marketing };
            Assert.That(DebugFlagCompiler.Translate(leaf, input).Result, Is.EqualTo(input is DebugBuildType.Marketing));
            Assert.Throws<InvalidOperationException>(() => leaf.Evaluate());
        }
        [TestCase(true)] [TestCase(false)]
        public void EmptyFormulaIdentitiesMatchPropositions(bool and) {
            var formula = Formula(and ? new ConnectiveAnd() : new ConnectiveOr());
            Assert.That(DebugFlagCompiler.Translate(formula, DebugBuildType.Final).Result, Is.EqualTo(and));
            Assert.That(formula.Evaluate(), Is.EqualTo(and));
        }
        [TestCase(0, true)] [TestCase(1, true)] [TestCase(2, false)]
        public void ThresholdsCountEveryOperand(int count, bool result) {
            var atLeast = new ConnectiveAtLeast(); Set(atLeast, "count", count);
            var formula = Formula(atLeast, new PropositionTrue(), new PropositionFalse());
            Assert.That(DebugFlagCompiler.Translate(formula, DebugBuildType.Tester).Result, Is.EqualTo(result));
            Assert.That(formula.Evaluate(), Is.EqualTo(result));
        }
        [TestCase(0, false)] [TestCase(1, true)] [TestCase(2, true)]
        public void AtMostMatchesSource(int count, bool result) {
            var atMost = new ConnectiveAtMost(); Set(atMost, "count", count);
            var formula = Formula(atMost, new PropositionTrue(), new PropositionFalse());
            Assert.That(DebugFlagCompiler.Translate(formula, DebugBuildType.Tester).Result, Is.EqualTo(result));
            Assert.That(formula.Evaluate(), Is.EqualTo(result));
        }
        [Test] public void NestedNotAndOrHaveThreeTypeTruthTable() {
            var not = new PropositionNot(); Set(not, "proposition", new BuildTypeIs { type = DebugBuildType.Final });
            var formula = Formula(new ConnectiveAnd(), not, Formula(new ConnectiveOr(), new BuildTypeIs { type = DebugBuildType.Tester }, new BuildTypeIs { type = DebugBuildType.Marketing }));
            foreach (var type in new[] { DebugBuildType.Final, DebugBuildType.Tester, DebugBuildType.Marketing }) Assert.That(DebugFlagCompiler.Translate(formula, type).Result, Is.EqualTo(type is not DebugBuildType.Final));
        }
        [Test] public void TreeRejectsNullRuntimeCycleAndMissingExternal() {
            Assert.Throws<InvalidOperationException>(() => DebugFlagCompiler.Translate(null, DebugBuildType.Final));
            Assert.Throws<InvalidOperationException>(() => DebugFlagCompiler.Translate(new RuntimeLeaf(), DebugBuildType.Final));
            Assert.Throws<InvalidOperationException>(() => DebugFlagCompiler.Translate(new PropositionExternal(), DebugBuildType.Final));
            var cycle = new PropositionNot(); Set(cycle, "proposition", cycle);
            Assert.That(Assert.Throws<InvalidOperationException>(() => DebugFlagCompiler.Translate(cycle, DebugBuildType.Final)).Message, Does.Contain("cycle"));
        }
        [Test] public void SharedNodesAreNotMistakenForCycles() {
            var leaf = new BuildTypeIs { type = DebugBuildType.Tester }; var formula = Formula(new ConnectiveAnd(), leaf, leaf);
            Assert.That(DebugFlagCompiler.Translate(formula, DebugBuildType.Tester).Result, Is.True);
        }
        [Test] public void PropositionsExposeReadOnlyAccessWithoutMutatingSemantics() {
            var formula = Formula(new ConnectiveAnd(), new PropositionTrue());
            Assert.That(formula.Connective, Is.TypeOf<ConnectiveAnd>());
            Assert.Throws<NotSupportedException>(() => ((IList<IProposition>)formula.Operands)[0] = new PropositionFalse());
            Assert.That(formula.Evaluate(), Is.True);
        }
        [Test] public void FormulaAssetSourceCanBeTranslatedWithoutCallingEvaluate() {
            var asset = ScriptableObject.CreateInstance<PropositionSO>(); Set(asset, "proposition", new BuildTypeIs { type = DebugBuildType.Marketing });
            var external = new PropositionExternal(); Set(external, "source", new SerObject<IProposition>(asset));
            Assert.That(external.Source, Is.SameAs(asset)); Assert.That(DebugFlagCompiler.Translate(external, DebugBuildType.Marketing).Result, Is.True); Object.DestroyImmediate(asset);
        }
        [Test] public void ExternalAssetChangesInvalidateAppliedHash() {
            var settings = ScriptableObject.CreateInstance<DebugProjectSettings>();
            var asset = ScriptableObject.CreateInstance<PropositionSO>();
            var external = new PropositionExternal(); Set(external, "source", new SerObject<IProposition>(asset));
            settings.flags.Add(new DebugFlag { id = 1, key = "External", condition = external });
            Set(asset, "proposition", new PropositionTrue()); var before = settings.Hash();
            Set(asset, "proposition", new PropositionFalse()); Assert.That(settings.Hash(), Is.Not.EqualTo(before));
            Object.DestroyImmediate(settings); Object.DestroyImmediate(asset);
        }

        [Test] public void LayoutMoveHasOnePlacementAndReturningToOthersDoesNotDeleteDeclaration() {
            var layout = new DebugLayout(); var a = new DebugRow(); var b = new DebugRow();
            layout.tabs.Add(new DebugTab { groups = new() { new DebugGroup { rows = new() { a, b } } } });
            layout.Move("A", a); layout.Move("A", b);
            Assert.That(a.elements, Is.Empty); Assert.That(b.elements, Is.EqualTo(new[] { "A" })); Assert.That(layout.Validate(), Is.Empty);
            layout.Move("A", null); Assert.That(layout.Placed, Is.Empty);
        }
        [Test] public void LayoutRejectsDuplicateIdsAndPlacements() {
            var layout = new DebugLayout { tabs = new() { new DebugTab { id = "same", groups = new() { new DebugGroup { id = "same", rows = new() { new DebugRow { elements = new() { "a", "a" } } } } } } } };
            Assert.That(layout.Validate().Length, Is.EqualTo(2));
        }
        [Test] public void DefaultOverlayKeepsTheGameCenterClear() {
            var config = new DebugToolsConfig();
            Assert.That(config.bubbleAnchor, Is.EqualTo(DebugAnchor.MiddleLeft));
            Assert.That(config.statsAnchor, Is.EqualTo(DebugAnchor.TopRight));
            var area = new Vector2(360, 720);
            var size = Vector2.one * DebugHost.BubbleSize;
            Assert.That(DebugHost.Anchor(config.bubbleAnchor, area, size, config.bubbleOffset), Is.EqualTo(new Vector2(6, 343)));
            Assert.That(DebugHost.Anchor(config.statsAnchor, area, new(110, 30), config.statsOffset), Is.EqualTo(new Vector2(246, 4)));
        }
        [Test] public void NineAnchorsAreDistinctAndCenteredCorrectly() {
            var positions = Enumerable.Range(0,9).Select(i => DebugHost.Anchor((DebugAnchor)i, new(360,720), new(48,48), new(16,16))).ToArray();
            Assert.That(positions.Distinct().Count(), Is.EqualTo(9)); Assert.That(positions[4], Is.EqualTo(new Vector2(156,336))); Assert.That(positions[2], Is.EqualTo(new Vector2(296,16)));
        }
        [Test] public void LogStormBoundsPendingAndStoredTextIncludingConcurrentCallbacks() {
            var buffer = new DebugLogBuffer(16, 2048, 256);
            Parallel.For(0, 4000, i => buffer.Add(new string('x', 500), new string('s', 500), LogType.Warning));
            Assert.That(buffer.PendingCount, Is.LessThanOrEqualTo(16)); Assert.That(buffer.TextBytes, Is.LessThanOrEqualTo(2048)); Assert.That(buffer.Dropped, Is.GreaterThan(3900));
            var entries = buffer.Snapshot(); Assert.That(entries.Length, Is.LessThanOrEqualTo(16)); Assert.That(entries.All(e => e.Bytes <= 256), Is.True); Assert.That(entries[0].Message, Does.Contain("clipped"));
            buffer.Clear(); Assert.That(buffer.TextBytes, Is.Zero); Assert.That(buffer.Dropped, Is.Zero);
        }
        [Test] public void LogClearDoesNotTouchUnityLoggingAndExportReportsDrops() {
            var buffer = new DebugLogBuffer(2, 1024, 128);
            buffer.Add("a", "stack", LogType.Log); buffer.Add("b", "stack", LogType.Error); buffer.Add("c", "stack", LogType.Exception);
            Assert.That(buffer.Export(), Does.Contain("Dropped: 1").And.Contain("Build:")); Assert.That(buffer.Snapshot().Select(e => e.Message), Is.EqualTo(new[] { "b", "c" }));
        }
        [Test] public async Task ExecutionReportsUnavailableExceptionAndCancellationWithoutRetry() {
            var execution = new DebugExecution(); var calls = 0;
            var unavailable = await execution.Run(() => { ++calls; return Task.FromResult(DebugResult.Success()); }, () => DebugResult.Unavailable("Not ready"));
            Assert.That(calls, Is.Zero); Assert.That(unavailable.Outcome, Is.EqualTo(DebugOutcome.Unavailable));
            var failure = await execution.Run(() => throw new InvalidOperationException("domain failure"), null);
            Assert.That(failure.Message, Does.Contain("domain failure"));
            var canceled = await execution.Run(() => throw new OperationCanceledException("cancel"), null);
            Assert.That(canceled.Message, Does.Contain("Canceled")); Assert.That(execution.Running, Is.False);
        }
        [Test] public async Task AsyncActionDoesNotDoubleSubmit() {
            var completion = new TaskCompletionSource<DebugResult>(); var execution = new DebugExecution(); var count = 0;
            Task<DebugResult> Action() { ++count; return completion.Task; }
            var first = execution.Run(Action, null); var second = await execution.Run(Action, null);
            Assert.That(count, Is.EqualTo(1)); Assert.That(second.Outcome, Is.EqualTo(DebugOutcome.Unavailable)); completion.SetResult(DebugResult.Success("Actual result")); Assert.That((await first).Message, Is.EqualTo("Actual result"));
        }
        [Test] public void OptionDoesNotReadGetterUntilAvailableAndPreviewDoesNotCallOwner() {
            var reads = 0; var setters = 0;
            DebugWidgets.Option<int>("Number", () => { ++reads; return 1; }, _ => ++setters, () => DebugResult.Unavailable("Boot failed"), null, null, null, false);
            DebugWidgets.Option<int>("Preview", () => throw new Exception(), _ => throw new Exception(), null, () => throw new Exception(), null, null, true);
            DebugWidgets.Option<DebugBuildType>("Enum preview", () => throw new Exception(), _ => throw new Exception(), null, () => throw new Exception(), null, null, true);
            Assert.That(reads, Is.Zero); Assert.That(setters, Is.Zero);
        }
        [Test] public void PreferenceIsMemberBoundAndDoesNotReplayCallbacks() {
            var pref = new DebugPreference<int>(17, "test"); Assert.Throws<InvalidOperationException>(() => { var unused = pref.Value; });
            pref.BindGenerated("Tests.Preference"); pref.Reset(); Assert.That(pref.Value, Is.EqualTo(17)); pref.Value = 29; Assert.That(pref.Value, Is.EqualTo(29)); pref.Reset(); Assert.That(pref.Value, Is.EqualTo(17));
        }
        [Test] public void FinalFlagActivatorFailureNamesItsObjectInsteadOfReturningFalse() {
            var host = new GameObject("MissingFlagFixture"); var component = host.AddComponent<DebugFlagActivator>(); component.Flag = (DebugFlagKey)int.MaxValue;
            var method = typeof(DebugFlagActivator).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var error = Assert.Throws<System.Reflection.TargetInvocationException>(() => method.Invoke(component, null)); Assert.That(error.InnerException.Message, Does.Contain("MissingFlagFixture")); Object.DestroyImmediate(host);
        }
        private static PropositionFormula Formula(IConnective connective, params IProposition[] operands) {
            var formula = new PropositionFormula(); var list = new ListSerRef<IProposition>(); foreach (var node in operands) list.Add(node);
            Set(formula, "connective", connective); Set(formula, "operands", list); return formula;
        }
        private static void Set(object target, string name, object value) { target.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(target, value); }
        [Serializable] private sealed class RuntimeLeaf : global::RiseOn.Proposition.Proposition { public override bool Evaluate() { throw new Exception("Never execute runtime propositions"); } }
    }
}