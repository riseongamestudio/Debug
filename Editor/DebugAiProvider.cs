using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Debug.Editor {
    [InitializeOnLoad]
    internal static class DebugAiRegistration {
        static DebugAiRegistration() {
            Revision.RegisterContext("debug.authoring", DebugSetupBackend.AuthoringState);
            var actions = new List<ICoreAction>();
            ProviderRegistry.Register<EmptyActionInput>(new DebugSetupAction(DebugSetupAction.Create), actions);
            ProviderRegistry.Register<EmptyActionInput>(new DebugSetupAction(DebugSetupAction.PreviewCatalog), actions);
            ProviderRegistry.Register<EmptyActionInput>(new DebugSetupAction(DebugSetupAction.ApplyCatalog), actions);
            ProviderRegistry.Register(new DebugIssueProvider(), actions.ToArray());
        }
    }

    internal sealed class DebugIssueProvider : IIssueProvider {
        public string Id => "debug";
        public string DisplayName => "RiseOn Debug";
        public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) {
            return CollectSafely(() => DebugValidation.Issues(DebugProjectSettings.Find()));
        }
        internal static IssueDescriptor[] CollectSafely(Func<IEnumerable<string>> validate) {
            try { return Project(validate()); }
            catch (Exception) { throw new InvalidOperationException("Debug settings could not be inspected. Review Debug settings in the Editor."); }
        }
        internal static IssueDescriptor[] Project(IEnumerable<string> messages) =>
            SettingsIssueProjection.DescribeAll("debug", messages.Select(Describe));

        private static SettingsIssue Describe(string message) {
            switch (message) {
                case "Unsupported Debug settings version.": return Issue("settings-version", "settings", "Unsupported Debug settings version.");
                case "Flag IDs must be positive and unique.": return Issue("flag-ids", "settings", "Flag IDs must be positive and unique.");
                case "Flag keys must be unique.": return Issue("flag-keys", "settings", "Flag keys must be unique.");
                case "Menu tab/group/row IDs must be unique and nonempty.": return Issue("menu-ids", "settings", "Menu tab/group/row IDs must be unique and nonempty.");
                case "Each element can have only one curated placement.": return Issue("menu-placement", "settings", "Each element can have only one curated placement.");
                case "Curated tabs/groups need nonempty labels and IDs outside the reserved automatic tabs.": return Issue("menu-labels", "settings", "Curated tabs/groups need nonempty labels and IDs outside the reserved automatic tabs.");
                case DebugToolsConfig.SortingOrderIssue: return Issue("sorting-order", "settings", DebugToolsConfig.SortingOrderIssue);
                case "Log entries/text/per-entry budgets are invalid.": return Issue("log-budget", "settings", "Log entries/text/per-entry budgets are invalid.");
                case "Stats interval must be positive and finite.": return Issue("stats-interval", "settings", "Stats interval must be positive and finite.");
                case "Recovery gesture requires at least two taps, positive interval and size.": return Issue("recovery-gesture", "settings", "Recovery gesture requires at least two taps, positive interval and size.");
                case "Overlay anchor/offset is invalid; offsets must be finite and nonnegative.": return Issue("overlay-offset", "settings", "Overlay anchor/offset is invalid; offsets must be finite and nonnegative.");
            }
            if (message == "Create Debug settings, then " + DebugApply.Label + " before Play or build.")
                return Issue("settings-missing", "settings", "Create Debug settings and apply them before Play or build.");
            if (message != null && message.StartsWith("Invalid C# flag key: ", StringComparison.Ordinal))
                return PrivateIssue("flag-key", "A Debug flag key is not a valid supported C# identifier.", message);
            if (message != null && message.StartsWith("Debug tool assets must be outside Resources/StreamingAssets/preloaded assets: ", StringComparison.Ordinal))
                return PrivateIssue("tool-asset-location", "A Debug tool asset is in Resources, StreamingAssets or preloaded assets. Move or remove that reference.", message);
            return PrivateIssue("configuration-invalid", "Debug configuration is invalid. Review flag propositions and Debug settings in the Editor.", message);
        }
        private static SettingsIssue PrivateIssue(string rule, string safeMessage, string message) =>
            new SettingsIssue(BuildTarget.NoTarget, true, message).WithPrivateIdentity(rule, safeMessage);
        private static SettingsIssue Issue(string rule, string subject, string safeMessage) =>
            new SettingsIssue(BuildTarget.NoTarget, true, safeMessage).WithIdentity(rule, subject, safeMessage);
    }
}