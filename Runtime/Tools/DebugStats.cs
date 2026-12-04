using System;
using Unity.Profiling;

namespace RiseOn.Debug {
    internal sealed class DebugStats : IDisposable {
        private ProfilerRecorder memory;
        private int frames;
        private double elapsed;
        internal DebugStats() { memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory", 1); }
        internal bool Sample(float delta, float interval, out string text) {
            ++frames; elapsed += delta; text = null;
            if (elapsed < interval) return false;
            var mem = memory.Valid && memory.Count > 0 ? (memory.LastValue / (1024d * 1024)).ToString("F1") + " MiB" : "N/A";
            text = $"{frames / elapsed:F1} FPS · {elapsed * 1000 / frames:F1} ms/frame\nTotal Used Memory: {mem}";
            frames = 0; elapsed = 0; return true;
        }
        public void Dispose() { memory.Dispose(); }
    }
}