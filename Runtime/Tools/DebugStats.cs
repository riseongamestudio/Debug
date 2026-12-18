using System;
using Unity.Profiling;

namespace RiseOn.Debug {
    internal sealed class DebugStats : IDisposable {
        private ProfilerRecorder memory;
        private const int Window = 600;
        private readonly float[] samples = new float[Window];
        private readonly float[] slowest = new float[Window / 100];
        private int cursor, count;
        private int frames;
        private double elapsed;
        internal DebugStats() { memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory", 1); }
        internal static string FormatMemory(long bytes) {
            if (bytes <= 0) return "N/A";
            var mib = bytes / (1024d * 1024);
            return mib < 0.05d ? $"<{0.1d:F1} MiB" : mib < 1 ? $"{mib:F1} MiB" : $"{mib:F0} MiB";
        }
        internal bool Sample(float delta, float interval, out string text) {
            text = null;
            if (!(delta > 0) || !float.IsFinite(delta)) return false;
            if (count < Window) ++count;
            samples[cursor] = delta;
            cursor = (cursor + 1) % Window;
            ++frames; elapsed += delta;
            if (elapsed < interval) return false;
            // A newly started recorder can expose a slot before it has a usable reading.
            var mem = FormatMemory(memory.Valid && memory.Count > 0 ? memory.LastValue : 0L);
            var low = count < 100 ? "-" : Low().ToString("F0");
            text = $"{frames / elapsed:F0} FPS · 1% Low {low}\nMemory {mem}";
            frames = 0; elapsed = 0; return true;
        }
        // Frame rate over the slowest 1% of the same rolling window, rounded up to a full frame.
        private double Low() {
            int size = (count + 99) / 100;
            Array.Clear(slowest, 0, size);
            for (int i = 0; i < count; ++i) {
                float sample = samples[i];
                int j = size - 1;
                if (sample <= slowest[j]) continue;
                while (j > 0 && sample > slowest[j - 1]) {
                    slowest[j] = slowest[j - 1];
                    --j;
                }
                slowest[j] = sample;
            }
            double seconds = 0;
            for (int i = 0; i < size; ++i) seconds += slowest[i];
            return size / seconds;
        }
        public void Dispose() { memory.Dispose(); }
    }
}