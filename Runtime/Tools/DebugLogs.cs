using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace RiseOn.Debug {
    internal readonly struct DebugLogEntry {
        internal DebugLogEntry(string message, string stack, LogType type, DateTime time) { Message = message; Stack = stack; Type = type; Time = time; }
        internal string Message { get; }
        internal string Stack { get; }
        internal LogType Type { get; }
        internal DateTime Time { get; }
        internal int Bytes => (Message.Length + Stack.Length) * sizeof(char);
    }
    internal sealed class DebugLogBuffer {
        private readonly object sync = new();
        private readonly Queue<DebugLogEntry> pending = new();
        private readonly Queue<DebugLogEntry> stored = new();
        private readonly int capacity, budget, entryLimit;
        private int bytes;
        private long dropped;
        internal DebugLogBuffer(int capacity, int budget, int entryLimit) {
            if (capacity < 1 || budget < 128 || entryLimit < 64 || entryLimit > budget) throw new ArgumentOutOfRangeException(nameof(capacity), "Invalid Debug log budgets.");
            this.capacity = capacity; this.budget = budget; this.entryLimit = entryLimit;
        }
        internal long Dropped { get { lock (sync) return dropped; } }
        internal int TextBytes { get { lock (sync) return bytes; } }
        internal int PendingCount { get { lock (sync) return pending.Count; } }
        internal void Add(string message, string stack, LogType type) {
            lock (sync) {
                var chars = entryLimit / 2;
                message ??= ""; stack ??= "";
                if (message.Length + stack.Length > chars) {
                    var keep = Math.Min(message.Length, chars - 12);
                    message = message.Substring(0, keep) + " [clipped]";
                    stack = stack.Substring(0, Math.Min(stack.Length, Math.Max(0, chars - message.Length)));
                }
                var entry = new DebugLogEntry(message, stack, type, DateTime.UtcNow);
                while (stored.Count + pending.Count >= capacity || bytes + entry.Bytes > budget) {
                    if (stored.Count > 0) bytes -= stored.Dequeue().Bytes;
                    else if (pending.Count > 0) bytes -= pending.Dequeue().Bytes;
                    else break;
                    ++dropped;
                }
                pending.Enqueue(entry); bytes += entry.Bytes;
            }
        }
        internal DebugLogEntry[] Snapshot() {
            lock (sync) { while (pending.Count > 0) stored.Enqueue(pending.Dequeue()); return stored.ToArray(); }
        }
        internal void Clear() { lock (sync) { stored.Clear(); pending.Clear(); bytes = 0; dropped = 0; } }
        internal string Export() {
            var entries = Snapshot();
            var text = new StringBuilder(DebugToolsSdk.BuildInfo + "\nDropped: " + Dropped + "\n");
            foreach (var e in entries) text.AppendLine($"{e.Time:O} [{e.Type}] {e.Message}\n{e.Stack}");
            return text.ToString();
        }
    }
    internal static class DebugLogs {
        internal static DebugLogBuffer Buffer { get; private set; }
        internal static void Start(DebugToolsConfig config) {
            Application.logMessageReceivedThreaded -= Collect;
            Buffer = new(config.logEntries, config.logTextBytes, config.logEntryBytes);
            if (DebugSdk.IsEnabled(DebugFeature.Console)) Application.logMessageReceivedThreaded += Collect;
        }
        internal static void Reset() { Application.logMessageReceivedThreaded -= Collect; Buffer = null; }
        private static void Collect(string message, string stack, LogType type) { Buffer?.Add(message, stack, type); }
    }
}