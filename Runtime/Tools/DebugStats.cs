using System;
using Unity.Profiling;

namespace RiseOn.Debug {
    internal sealed class DebugStats : IDisposable {
        private ProfilerRecorder memory;
        private int frames;
        private double elapsed;
        internal DebugStats() { memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory", 1); }
        internal static string FormatMemory(long bytes) {
            if (bytes <= 0) return "N/A";
            var mib = bytes / (1024d * 1024);
            return mib < 0.05d ? $"<{0.1d:F1} MiB" : mib < 1 ? $"{mib:F1} MiB" : $"{mib:F0} MiB";
        }
        internal bool Sample(float delta, float interval, out string text) {
            ++frames; elapsed += delta; text = null;
            if (elapsed < interval) return false;
            // A newly started recorder can expose a slot before it has a usable reading.
            var mem = FormatMemory(memory.Valid && memory.Count > 0 ? memory.LastValue : 0L);
            text = $"{frames / elapsed:F0} FPS\nMemory {mem}";
            frames = 0; elapsed = 0; return true;
        }
        public void Dispose() { memory.Dispose(); }
    }
}