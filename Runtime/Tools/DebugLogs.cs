using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using UnityEngine;

namespace RiseOn.Debug {
    internal readonly struct DebugLogEntry {
        internal DebugLogEntry(string message, string stack, LogType type, DateTime time) : this(0, message, stack, type, time) { }
        internal DebugLogEntry(long id, string message, string stack, LogType type, DateTime time) { Id = id; Message = message; Stack = stack; Type = type; Time = time; }
        internal long Id { get; }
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
        private static long nextId;
        private long dropped, version;
        internal DebugLogBuffer(int capacity, int budget, int entryLimit) {
            if (capacity < 1 || budget < 128 || entryLimit < 64 || entryLimit > budget) throw new ArgumentOutOfRangeException(nameof(capacity), "Invalid Debug log budgets.");
            this.capacity = capacity; this.budget = budget; this.entryLimit = entryLimit;
        }
        internal long Version { get { lock (sync) return version; } }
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
                var entry = new DebugLogEntry(Interlocked.Increment(ref nextId), message, stack, type, DateTime.UtcNow);
                while (stored.Count + pending.Count >= capacity || bytes + entry.Bytes > budget) {
                    if (stored.Count > 0) bytes -= stored.Dequeue().Bytes;
                    else if (pending.Count > 0) bytes -= pending.Dequeue().Bytes;
                    else break;
                    ++dropped;
                }
                pending.Enqueue(entry); bytes += entry.Bytes; ++version;
            }
        }
        internal DebugLogEntry[] Snapshot() {
            lock (sync) { while (pending.Count > 0) stored.Enqueue(pending.Dequeue()); return stored.ToArray(); }
        }
        // Copy and version are captured under one lock so a concurrent callback cannot
        // make a view acknowledge a version whose entries it has not observed.
        internal long CopyTo(List<DebugLogEntry> entries) {
            lock (sync) {
                while (pending.Count > 0) stored.Enqueue(pending.Dequeue());
                entries.Clear(); foreach (var entry in stored) entries.Add(entry);
                return version;
            }
        }
        internal void Clear() { lock (sync) { stored.Clear(); pending.Clear(); bytes = 0; dropped = 0; ++version; } }
        internal string Export() {
            var entries = Snapshot();
            var text = new StringBuilder(DebugToolsSdk.BuildInfo + "\nDropped: " + Dropped + "\n");
            foreach (var e in entries) text.AppendLine($"{e.Time:O} [{e.Type}] {e.Message}\n{e.Stack}");
            return text.ToString();
        }
    }
    internal readonly struct DebugLogRow {
        internal DebugLogRow(DebugLogEntry entry, int count, string summary) { Entry = entry; Count = count; Summary = summary; }
        internal DebugLogEntry Entry { get; }
        internal int Count { get; }
        internal string Summary { get; }
    }
    internal sealed class DebugLogView {
        private readonly List<DebugLogEntry> entries = new();
        private readonly List<DebugLogRow> nextRows = new();
        private readonly Dictionary<CollapseKey, int> groups = new();
        private readonly Dictionary<long, int> indices = new();
        // Only displayed summaries are materialized, on the view's refresh path.
        private readonly Dictionary<long, string> summaries = new();
        private readonly List<long> expiredSummaries = new();
        private DebugLogBuffer buffer;
        private long version;
        private string search, severity;
        private bool collapse, initialized;
        internal int InfoCount { get; private set; }
        internal int WarningCount { get; private set; }
        internal int ErrorCount { get; private set; }
        internal List<DebugLogRow> Rows { get; } = new();
        internal long RowsVersion { get; private set; }
        internal int IndexOf(long id) => indices.TryGetValue(id, out var index) ? index : -1;
        internal bool Refresh(DebugLogBuffer buffer, string search, string severity, bool collapse) {
            search ??= ""; severity ??= "All";
            if (initialized && ReferenceEquals(this.buffer, buffer) && version == (buffer?.Version ?? 0) &&
                string.Equals(this.search, search, StringComparison.Ordinal) && string.Equals(this.severity, severity, StringComparison.Ordinal) && this.collapse == collapse) return false;
            if (!ReferenceEquals(this.buffer, buffer)) summaries.Clear();
            version = buffer?.CopyTo(entries) ?? 0;
            if (buffer == null) entries.Clear();
            this.buffer = buffer; this.search = search; this.severity = severity; this.collapse = collapse; initialized = true;
            PruneSummaries();
            InfoCount = WarningCount = ErrorCount = 0;
            nextRows.Clear(); groups.Clear(); indices.Clear();
            foreach (var entry in entries) {
                if (entry.Message.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 && entry.Stack.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (entry.Type == LogType.Log) ++InfoCount;
                else if (entry.Type == LogType.Warning) ++WarningCount;
                else if (IsError(entry.Type)) ++ErrorCount;
                if (!Matches(entry.Type, severity)) continue;
                var key = new CollapseKey(entry);
                if (collapse && groups.TryGetValue(key, out var index)) {
                    var row = nextRows[index];
                    nextRows[index] = new DebugLogRow(row.Entry, row.Count + 1, row.Summary);
                    indices.Add(entry.Id, index);
                } else {
                    index = nextRows.Count;
                    nextRows.Add(new DebugLogRow(entry, 1, Summary(entry)));
                    indices.Add(entry.Id, index);
                    if (collapse) groups.Add(key, index);
                }
            }
            PublishRows();
            return true;
        }
        private void PublishRows() {
            bool changed = Rows.Count != nextRows.Count;
            for (var i = 0; !changed && i < Rows.Count; ++i)
                changed = Rows[i].Entry.Id != nextRows[i].Entry.Id || Rows[i].Count != nextRows[i].Count;
            // Entry IDs identify immutable messages, stacks, timestamps and summaries.
            // Counter-only changes must not rebind the list or disturb its scroll state.
            if (changed) { Rows.Clear(); Rows.AddRange(nextRows); ++RowsVersion; }
            nextRows.Clear();
        }
        private static bool IsError(LogType type) => type is LogType.Error or LogType.Assert or LogType.Exception;
        private static bool Matches(LogType type, string severity) => severity switch {
            "All" => true, "Log" => type == LogType.Log, "Warning" => type == LogType.Warning,
            "Error" => type == LogType.Error, "Assert" => type == LogType.Assert,
            "Exception" => type == LogType.Exception, "Errors" => IsError(type), _ => false
        };
        private void PruneSummaries() {
            if (entries.Count == 0) { summaries.Clear(); return; }
            // Buffer IDs increase in FIFO order, even across Clear. Filters may
            // populate the cache out of order, so inspect keys rather than age.
            var first = entries[0].Id;
            foreach (var id in summaries.Keys) if (id < first) expiredSummaries.Add(id);
            foreach (var id in expiredSummaries) summaries.Remove(id);
            expiredSummaries.Clear();
        }
        private string Summary(DebugLogEntry entry) {
            if (summaries.TryGetValue(entry.Id, out var summary)) return summary;
            var message = entry.Message;
            summary = message;
            foreach (var c in message) {
                if (!IsSeparator(c)) continue;
                summary = string.Create(message.Length, message, static (span, text) => {
                    for (var i = 0; i < text.Length; ++i) span[i] = IsSeparator(text[i]) ? ' ' : text[i];
                });
                break;
            }
            summaries.Add(entry.Id, summary);
            return summary;
        }
        private static bool IsSeparator(char c) => c is '\r' or '\n' or '\u0085' or '\u2028' or '\u2029';
        private readonly struct CollapseKey : IEquatable<CollapseKey> {
            private readonly LogType type;
            private readonly string message, stack;
            internal CollapseKey(DebugLogEntry entry) { type = entry.Type; message = entry.Message; stack = entry.Stack; }
            public bool Equals(CollapseKey other) => type == other.type && string.Equals(message, other.message, StringComparison.Ordinal) && string.Equals(stack, other.stack, StringComparison.Ordinal);
            public override bool Equals(object obj) => obj is CollapseKey other && Equals(other);
            public override int GetHashCode() { unchecked { return ((int)type * 397 ^ message.GetHashCode()) * 397 ^ stack.GetHashCode(); } }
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