using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using RiseOn.Debug.Editor;

namespace RiseOn.Debug.Tests {
    public sealed class DebugSetupActionTests {
        sealed class Backend : IDebugSetupBackend {
            internal string revision = "project-before", state = "authoring-before";
            internal bool playing;
            internal int writes;
            internal Exception failure;
            internal Action previewing;
            internal List<FileChange> changes = new() { new FileChange("Assets/RiseOn/Debug/Generated/Debug.RiseOnDebugGenerator.additionalfile", "old", "new", "update") };
            public string Revision => revision;
            public string State => state;
            public bool Playing => playing;
            public List<FileChange> Preview(string id) { previewing?.Invoke(); return changes.Select(change => new FileChange(change.path, change.beforeHash, change.afterHash, change.operation)).ToList(); }
            public void Apply(string id) { writes++; if (failure != null) throw failure; }
            public List<FileChange> Readback(List<FileChange> entries) => entries;
        }

        [TestCase(DebugSetupAction.Create)] [TestCase(DebugSetupAction.PreviewCatalog)] [TestCase(DebugSetupAction.ApplyCatalog)]
        public void DiscoveryRegistersTypedHeadlessActions(string id) {
            Assert.IsTrue(ProviderRegistry.TryGetAction(id, out var action));
            Assert.IsInstanceOf<ITypedCoreAction>(action);
            Assert.IsTrue(action.Descriptor.headless);
            Assert.AreEqual(id != DebugSetupAction.PreviewCatalog, action.Descriptor.requiresRequestId);
            Assert.AreEqual("{}", action.Descriptor.inputSchema);
        }

        [Test] public void PreviewListsOutputsAndApplyDelegatesToOfficialBackendOnce() {
            var backend = new Backend(); var action = new DebugSetupAction(DebugSetupAction.ApplyCatalog, backend);
            var plan = action.Preview("{}"); Assert.AreEqual(0, backend.writes);
            Assert.AreEqual(backend.changes[0].path, plan.changes[0].path); Assert.IsTrue(plan.requiresRecompile);
            var result = action.Apply(plan, plan.revision);
            Assert.AreEqual("applied", result.status); Assert.IsTrue(result.changed); Assert.IsTrue(result.requiresRecompile); Assert.AreEqual(1, backend.writes);
        }
        [Test] public void CatalogPreviewExecutionIsReadOnlyEvenWhenOutputsDiffer() {
            var backend = new Backend(); var action = new DebugSetupAction(DebugSetupAction.PreviewCatalog, backend);
            var plan = action.Preview("{}"); var result = action.Apply(plan, plan.revision);
            Assert.AreEqual("previewed", result.status); Assert.IsFalse(result.changed); Assert.IsFalse(result.requiresRecompile); Assert.IsFalse(plan.requiresRecompile); Assert.AreEqual(0, backend.writes);
        }
        [Test] public void RepeatedCurrentInputsAreNoOpWithoutWriterOrCompilation() {
            var backend = new Backend { changes = new List<FileChange>() }; var action = new DebugSetupAction(DebugSetupAction.ApplyCatalog, backend);
            var plan = action.Preview("{}"); Assert.IsFalse(plan.requiresRecompile);
            var result = action.Apply(plan, plan.revision);
            Assert.AreEqual("noOp", result.status); Assert.IsFalse(result.changed); Assert.IsFalse(result.requiresRecompile); Assert.AreEqual(0, backend.writes);
        }
        [TestCase("revision")] [TestCase("authoring")] [TestCase("checkpoint")] [TestCase("output")] [TestCase("tampered-list")] [TestCase("tampered-state")]
        public void StaleOrForgedPlansCannotWrite(string change) {
            var backend = new Backend(); var action = new DebugSetupAction(DebugSetupAction.ApplyCatalog, backend); var plan = action.Preview("{}");
            if (change == "revision") backend.revision = "edited";
            if (change == "authoring" || change == "checkpoint") backend.state = "edited";
            if (change == "output") backend.changes[0].beforeHash = "same-length-same-timestamp-edit";
            if (change == "tampered-list") plan.changes.Clear();
            if (change == "tampered-state") plan.preparationJson = "forged";
            Assert.AreEqual("stalePlan", action.Apply(plan, plan.revision).status); Assert.AreEqual(0, backend.writes);
        }
        [TestCase(null)] [TestCase("")] [TestCase("wrong")]
        public void MissingOrWrongExpectedRevisionCannotWrite(string expected) {
            var backend = new Backend(); var action = new DebugSetupAction(DebugSetupAction.Create, backend);
            Assert.AreEqual("stalePlan", action.Apply(action.Preview("{}"), expected).status); Assert.AreEqual(0, backend.writes);
        }
        [Test] public void AnotherActionCannotReuseThePlan() {
            var backend = new Backend(); var action = new DebugSetupAction(DebugSetupAction.ApplyCatalog, backend); var plan = action.Preview("{}");
            plan.actionId = DebugSetupAction.Create;
            Assert.AreEqual("invalidInput", action.Apply(plan, plan.revision).status); Assert.AreEqual(0, backend.writes);
        }
        [TestCase("{\"force\":true}")] [TestCase("{\"force\":true,\"force\":false}")] [TestCase("[]")] [TestCase("null")]
        public void UndeclaredInputIsRejectedBeforeWriting(string input) {
            var backend = new Backend(); var action = new DebugSetupAction(DebugSetupAction.ApplyCatalog, backend);
            Assert.Throws<ArgumentException>(() => action.Preview(input)); Assert.AreEqual(0, backend.writes);
        }
        [Test] public void UnsavedEditsDuringPreviewAreRejected() {
            var backend = new Backend(); var action = new DebugSetupAction(DebugSetupAction.ApplyCatalog, backend);
            backend.previewing = () => backend.state = "edited";
            Assert.Throws<InvalidOperationException>(() => action.Preview("{}")); Assert.AreEqual(0, backend.writes);
        }
        [Test] public void PlayModeRefusesMutationWithoutOpeningUi() {
            var backend = new Backend(); var action = new DebugSetupAction(DebugSetupAction.ApplyCatalog, backend); var plan = action.Preview("{}");
            backend.playing = true;
            Assert.AreEqual("unsupportedMode", action.Apply(plan, plan.revision).status); Assert.AreEqual(0, backend.writes);
        }
        [Test] public void SafetyRefusalsAndIoFailuresAreSanitized() {
            var backend = new Backend { failure = new InvalidOperationException("PRIVATE FLAG") }; var action = new DebugSetupAction(DebugSetupAction.ApplyCatalog, backend);
            var result = action.Apply(action.Preview("{}"), backend.revision); Assert.AreEqual("needsInput", result.status); StringAssert.DoesNotContain("PRIVATE", result.message);
            backend.failure = new IOException("PRIVATE PATH");
            result = action.Apply(action.Preview("{}"), backend.revision); Assert.AreEqual("writeFailed", result.status); StringAssert.DoesNotContain("PRIVATE", result.message);
        }
    }
}