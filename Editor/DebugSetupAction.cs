using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RiseOn.Core.Editor;

namespace RiseOn.Debug.Editor {
    // The adapter owns no settings window, selection, confirmation or static page state.
    internal sealed class DebugSetupAction : ICoreAction {
        internal const string Create = "debug.settings.create";
        internal const string PreviewCatalog = "debug.catalog.preview";
        internal const string ApplyCatalog = "debug.catalog.apply";
        readonly IDebugSetupBackend backend;
        public ActionDescriptor Descriptor { get; }

        internal DebugSetupAction(string id) : this(id, new DebugSetupBackend()) { }
        internal DebugSetupAction(string id, IDebugSetupBackend backend) {
            if (id is not (Create or PreviewCatalog or ApplyCatalog)) throw new ArgumentException("Unknown Debug setup action.", nameof(id));
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
            Descriptor = new ActionDescriptor {
                id = id, kind = id == PreviewCatalog ? ActionKind.Edit : ActionKind.Mutation,
                headless = true, requiresRequestId = id != PreviewCatalog, requiresRecompile = id == ApplyCatalog,
                description = id == Create ? "Create authored Debug settings without replacing an existing asset" : id == PreviewCatalog ? "Preview Debug flags and command catalog without writing" : "Generate Debug flags and tools using the production compiler",
                sideEffects = id == Create ? "Creates Debug settings and Unity metadata" : id == PreviewCatalog ? "None" : "Saves authored settings, compiler and local Play inputs, panel/theme assets, local authoring snapshot and Unity metadata. Does not refactor caller scripts."
            };
        }

        public ActionPlan Preview(string inputJson) {
            ActionInput.Parse<EmptyActionInput>(inputJson);
            var revision = backend.Revision;
            var state = backend.State;
            var changes = backend.Preview(Descriptor.id);
            if (revision != backend.Revision || state != backend.State) throw new InvalidOperationException("Debug authoring changed during preview. Preview again.");
            return new ActionPlan {
                actionId = Descriptor.id, inputJson = inputJson ?? "{}", revision = revision,
                preparationJson = state, changes = changes,
                requiresRecompile = Descriptor.requiresRecompile && changes.Count > 0,
                warnings = changes.Any(change => string.IsNullOrEmpty(change.afterHash))
                    ? new[] { "Unity serializes assets and metadata on execution; paths with no predicted after-hash are included for review." } : Array.Empty<string>()
            };
        }

        public ActionResult Apply(ActionPlan plan, string expectedRevision) {
            if (plan == null || string.IsNullOrEmpty(expectedRevision) || plan.revision != expectedRevision || expectedRevision != backend.Revision)
                return Error("stalePlan", "Debug project revision changed. Preview again.");
            if (plan.actionId != Descriptor.id) return Error("invalidInput", "The plan belongs to another action.");
            try { ActionInput.Parse<EmptyActionInput>(plan.inputJson); }
            catch (ArgumentException) { return Error("invalidInput", "Debug setup requires an empty JSON object."); }
            try {
                if (string.IsNullOrEmpty(plan.preparationJson) || plan.preparationJson != backend.State)
                    return Error("stalePlan", "Debug authoring, command declarations or local outputs changed. Preview again.");
                if (Descriptor.id != PreviewCatalog && backend.Playing) return Error("unsupportedMode", "Change Debug settings outside Play mode.");
                var changes = backend.Preview(Descriptor.id);
                if (expectedRevision != backend.Revision || plan.preparationJson != backend.State || !SameChanges(plan.changes, changes))
                    return Error("stalePlan", "Debug outputs changed after preview. Preview again.");
                if (Descriptor.id == PreviewCatalog) return new ActionResult { status = "previewed", changes = changes };
                if (changes.Count == 0) return new ActionResult { status = "noOp" };
                backend.Apply(Descriptor.id);
                return new ActionResult { status = "applied", changed = true, changes = backend.Readback(changes), requiresRecompile = Descriptor.requiresRecompile };
            } catch (InvalidOperationException) { return Error("needsInput", "Debug setup needs valid authored settings. Review settings and preview again; flag renames/removals use the production refactor workflow."); }
            catch (IOException) { return Error("writeFailed", "Debug setup could not write its project files. Check file access and preview again."); }
            catch (UnauthorizedAccessException) { return Error("writeFailed", "Debug setup files are not writable. Check file access and preview again."); }
        }

        static bool SameChanges(List<FileChange> first, List<FileChange> second) => first != null && first.Count == second.Count && first.Zip(second,
            (a, b) => a != null && b != null && a.path == b.path && a.beforeHash == b.beforeHash && a.afterHash == b.afterHash && a.operation == b.operation).All(equal => equal);
        static ActionResult Error(string code, string message) => new() { status = code, errorCode = code, message = message };
    }

    internal interface IDebugSetupBackend {
        string Revision { get; }
        string State { get; }
        bool Playing { get; }
        List<FileChange> Preview(string id);
        void Apply(string id);
        List<FileChange> Readback(List<FileChange> changes);
    }
}