using System;
using System.Linq;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Debug.Editor {
    // Uses existing owner APIs and serialized fields. No Runtime API, asset format or GUID is modified.
    [InitializeOnLoad]
    internal static class DebugRootOverview {
        const string Page = "Project/RiseOn/Debug";
        static readonly IDisposable registration;
        static DebugRootOverview() {
            registration = RootOverviewRegistry.Register(new RootOverviewContribution("com.riseon.debug", "Debug", Page, true, Snapshot));
            AssemblyReloadEvents.beforeAssemblyReload += Dispose;
        }
        static void Dispose() {
            AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            registration.Dispose();
        }
        static RootOverviewContributionSnapshot Snapshot() {
            var owner = DebugProjectSettings.Find();
            var open = new RootOverviewAction("open-settings", "Open settings", () => SettingsService.OpenProjectSettings(Page));
            if (owner == null || !AssetDatabase.Contains(owner)) return new RootOverviewContributionSnapshot(
                issues: new[] { new RootOverviewIssue("settings-not-saved", "Using defaults. Create the owner's settings asset from its page before editing saved UI sorting.", RootOverviewSeverity.Info) },
                actions: new[] { open });
            var assetPath = AssetDatabase.GetAssetPath(owner);
            var checks = DebugCompiler.Issues(owner);
            return new RootOverviewContributionSnapshot(
                issues: checks.Select((x, i) => new RootOverviewIssue("configuration-" + i, x, RootOverviewSeverity.Warning)),
                actions: new[] { open },
                sorting: new[] {
                    new RootOverviewSortingDescriptor("tools", "Tools order", owner, "tools.sortingOrder", 25000, 20000, 29999, "Debug tools: required 20000..29999",
                    () => owner.tools.sortingOrder,
                    (expected, next) => {
                        RequireOwner(owner, assetPath);
                        if (owner.tools.sortingOrder != expected) throw new InvalidOperationException("Sorting value changed. Refresh before editing.");
                        if (next < 20000 || next > 29999) throw new ArgumentOutOfRangeException(nameof(next));
                        Undo.RecordObject(owner, "Edit Debug Tools order");
                        owner.tools.sortingOrder = next;
                        EditorUtility.SetDirty(owner); DeferredSave.Request(owner);
                        var problem = string.Join("\n", owner.tools.Validate().Where(message => message == DebugToolsConfig.SortingOrderIssue));
                        if (!string.IsNullOrEmpty(problem)) throw new InvalidOperationException(problem);
                        RootOverviewRegistry.Invalidate();
                    },
                    validate: () => string.Join("\n", owner.tools.Validate().Where(message => message == DebugToolsConfig.SortingOrderIssue)), scopeKey: "", scopeNote: "UI Toolkit panel/document. Cross-system Canvas/Panel coexistence is not asserted.")
                });
        }
        static void RequireOwner(DebugProjectSettings owner, string path) {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Edit sorting outside Play and compilation.");
            if (owner == null || !AssetDatabase.Contains(owner) || !ReferenceEquals(AssetDatabase.LoadAssetAtPath<DebugProjectSettings>(path), owner) || !ReferenceEquals(DebugProjectSettings.Find(), owner))
                throw new InvalidOperationException("Owner asset changed. Refresh and review the new owner before editing.");
        }
    }
}