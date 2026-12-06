namespace RiseOn.Debug {
    internal static class DebugApply {
        internal const string Label = "Apply flags and tools";
        internal const int Version = 1;
        internal const string Required = "Use " + Label + " in Project Settings > RiseOn > Debug before Play or build.";
        internal const string OlderSettings = "Debug settings were applied by an older version. Regenerate the Player category data once after upgrading. " + Required;
    }
}