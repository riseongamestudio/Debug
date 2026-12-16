using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace RiseOn.Debug.Tests {
    public sealed class DebugLogViewTests {
        private static DebugLogBuffer Buffer(int capacity = 64) => new(capacity, 8192, 512);
        [Test] public void VersionTracksAddAndClearButNotSnapshots() {
            var buffer = Buffer(); var initial = buffer.Version;
            buffer.Add("a", "", LogType.Log); Assert.That(buffer.Version, Is.GreaterThan(initial));
            var version = buffer.Version; buffer.Snapshot(); Assert.That(buffer.Version, Is.EqualTo(version));
            buffer.Clear(); Assert.That(buffer.Version, Is.GreaterThan(version));
        }
        [Test] public void IdsIncreaseAcrossClearAndEviction() {
            var buffer = Buffer(1); buffer.Add("a", "", LogType.Log); var first = buffer.Snapshot()[0].Id;
            buffer.Add("b", "", LogType.Log); var second = buffer.Snapshot()[0].Id;
            buffer.Clear(); buffer.Add("c", "", LogType.Log);
            Assert.That(first, Is.GreaterThan(0)); Assert.That(second, Is.GreaterThan(first)); Assert.That(buffer.Snapshot()[0].Id, Is.GreaterThan(second));
        }
        [Test] public void ReplacingBufferCannotReuseASelectedEntryId() {
            var a = Buffer(); a.Add("old", "", LogType.Log); var id = a.Snapshot()[0].Id;
            var b = Buffer(); b.Add("new", "", LogType.Log); var view = new DebugLogView(); view.Refresh(b, "", "All", false);
            Assert.That(b.Snapshot()[0].Id, Is.GreaterThan(id)); Assert.That(view.IndexOf(id), Is.EqualTo(-1));
        }
        [Test] public void RefreshSkipsUnchangedInputAndEqualFilterValues() {
            var buffer = Buffer(); buffer.Add("a", "", LogType.Log); var view = new DebugLogView();
            Assert.That(view.Refresh(buffer, "a", "All", false), Is.True);
            Assert.That(view.Refresh(buffer, new string(new[] { 'a' }), new string(new[] { 'A','l','l' }), false), Is.False);
            Assert.That(view.Refresh(buffer, "A", "All", false), Is.True);
            Assert.That(view.Refresh(buffer, "A", "Errors", false), Is.True);
            Assert.That(view.Refresh(buffer, "A", "Errors", true), Is.True);
            buffer.Add("a", "", LogType.Error); Assert.That(view.Refresh(buffer, "A", "Errors", true), Is.True);
        }
        [Test] public void UnchangedRefreshAllocatesNoManagedMemory() {
            var buffer = Buffer(); for (var i = 0; i < 64; ++i) buffer.Add("message " + i, "stack", LogType.Log);
            var view = new DebugLogView(); view.Refresh(buffer, "", "All", true);
            for (var i = 0; i < 1000; ++i) view.Refresh(buffer, "", "All", true);
            var before = GC.GetAllocatedBytesForCurrentThread(); var changes = 0;
            for (var i = 0; i < 10000; ++i) if (view.Refresh(buffer, "", "All", true)) ++changes;
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(changes, Is.Zero); Assert.That(allocated, Is.Zero);
        }
        [Test] public void SearchUsesMessageAndStackIgnoringCase() {
            var buffer = Buffer(); buffer.Add("Alpha", "stack", LogType.Log); buffer.Add("Beta", "ALPHA call", LogType.Warning); buffer.Add("other", "", LogType.Error);
            var view = new DebugLogView(); view.Refresh(buffer, "alpha", "All", false);
            Assert.That(view.Rows.Count, Is.EqualTo(2)); Assert.That(view.InfoCount, Is.EqualTo(1)); Assert.That(view.WarningCount, Is.EqualTo(1)); Assert.That(view.ErrorCount, Is.Zero);
        }
        [Test] public void CountsAreAfterSearchBeforeSeverityAndCollapse() {
            var buffer = Buffer();
            foreach (var type in new[] { LogType.Log, LogType.Log, LogType.Warning, LogType.Error, LogType.Assert, LogType.Exception }) buffer.Add("match", "", type);
            buffer.Add("hidden", "", LogType.Error); var view = new DebugLogView(); view.Refresh(buffer, "match", "Warning", true);
            Assert.That(view.InfoCount, Is.EqualTo(2)); Assert.That(view.WarningCount, Is.EqualTo(1)); Assert.That(view.ErrorCount, Is.EqualTo(3)); Assert.That(view.Rows.Count, Is.EqualTo(1));
            view.Refresh(buffer, "match", "All", true); Assert.That(view.Rows.Count, Is.EqualTo(5)); Assert.That(view.Rows[0].Count, Is.EqualTo(2));
        }
        [Test] public void SeverityNamesAreExactAndErrorsGroupsThreeTypes() {
            var buffer = Buffer(); foreach (var type in new[] { LogType.Log, LogType.Warning, LogType.Error, LogType.Assert, LogType.Exception }) buffer.Add("a", "", type);
            var view = new DebugLogView();
            foreach (var severity in new[] { "Log", "Warning", "Error", "Assert", "Exception" }) {
                view.Refresh(buffer, "", severity, false); Assert.That(view.Rows.Count, Is.EqualTo(1)); Assert.That(view.Rows[0].Entry.Type.ToString(), Is.EqualTo(severity));
            }
            view.Refresh(buffer, "", "Errors", false); Assert.That(view.Rows.Count, Is.EqualTo(3));
            view.Refresh(buffer, "", "error", false); Assert.That(view.Rows, Is.Empty);
        }
        [Test] public void CollapseDoesNotConfuseConcatenationOrSeverityCollisions() {
            var buffer = Buffer(); buffer.Add("ab", "c", LogType.Log); buffer.Add("a", "bc", LogType.Log); buffer.Add("ab", "c", LogType.Warning); buffer.Add("ab", "c", LogType.Log);
            var originals = buffer.Snapshot(); var view = new DebugLogView(); view.Refresh(buffer, "", "All", true);
            Assert.That(view.Rows.Count, Is.EqualTo(3)); Assert.That(view.Rows[0].Count, Is.EqualTo(2)); Assert.That(view.Rows[0].Entry.Id, Is.EqualTo(originals[0].Id));
            Assert.That(view.IndexOf(originals[3].Id), Is.Zero); Assert.That(view.IndexOf(originals[1].Id), Is.EqualTo(1)); Assert.That(view.IndexOf(originals[2].Id), Is.EqualTo(2));
        }
        [Test] public void SelectionLookupExcludesEvictedIdsAndRehomesCollapsedSiblings() {
            var buffer = Buffer(2); buffer.Add("same", "", LogType.Log); buffer.Add("same", "", LogType.Log); var original = buffer.Snapshot();
            var view = new DebugLogView(); view.Refresh(buffer, "", "All", true); Assert.That(view.IndexOf(original[1].Id), Is.Zero);
            buffer.Add("new", "", LogType.Log); view.Refresh(buffer, "", "All", true);
            Assert.That(view.IndexOf(original[0].Id), Is.EqualTo(-1)); Assert.That(view.Rows[0].Entry.Id, Is.EqualTo(original[1].Id)); Assert.That(view.Rows[0].Count, Is.EqualTo(1));
            view.Refresh(buffer, "", "Errors", true); Assert.That(view.IndexOf(original[1].Id), Is.EqualTo(-1));
            buffer.Clear(); view.Refresh(buffer, "", "All", false); Assert.That(view.Rows, Is.Empty); Assert.That(view.IndexOf(original[1].Id), Is.EqualTo(-1));
        }
        [Test] public void SummaryIsSingleLineAndPreservesFullDetails() {
            var buffer = Buffer(); const string text = "a\r\nb\u0085c\u2028d\u2029e"; buffer.Add(text, "stack\nline", LogType.Log);
            var view = new DebugLogView(); view.Refresh(buffer, "", "All", false);
            Assert.That(view.Rows[0].Summary, Is.EqualTo("a  b c d e")); Assert.That(view.Rows[0].Entry.Message, Is.EqualTo(text)); Assert.That(view.Rows[0].Entry.Stack, Is.EqualTo("stack\nline"));
        }
        [Test] public void ReplacingBufferWithSameVersionRefreshes() {
            var a = Buffer(); var b = Buffer(); a.Add("a", "", LogType.Log); b.Add("b", "", LogType.Log);
            var view = new DebugLogView(); view.Refresh(a, "", "All", false); Assert.That(view.Refresh(b, "", "All", false), Is.True); Assert.That(view.Rows[0].Summary, Is.EqualTo("b"));
            Assert.That(view.Refresh(null, null, null, false), Is.True); Assert.That(view.Rows, Is.Empty); Assert.That(view.Refresh(null, "", "All", false), Is.False);
        }
        [Test] public void ConcurrentStormKeepsBoundsUniqueIdsAndCoherentVersions() {
            var buffer = new DebugLogBuffer(16, 2048, 256); var view = new DebugLogView();
            var producer = Task.Run(() => Parallel.For(0, 4000, i => buffer.Add(new string('x', 500), new string('s', 500), LogType.Warning)));
            while (!producer.IsCompleted) view.Refresh(buffer, "", "All", true);
            producer.GetAwaiter().GetResult(); view.Refresh(buffer, "", "All", false);
            var snapshot = buffer.Snapshot();
            Assert.That(snapshot.Length, Is.LessThanOrEqualTo(16)); Assert.That(buffer.TextBytes, Is.LessThanOrEqualTo(2048)); Assert.That(buffer.Dropped, Is.GreaterThan(3900));
            Assert.That(snapshot.Select(e => e.Id).Distinct().Count(), Is.EqualTo(snapshot.Length)); Assert.That(snapshot.All(e => e.Bytes <= 256), Is.True);
            Assert.That(view.Rows.Select(r => r.Entry.Id), Is.EqualTo(snapshot.Select(e => e.Id))); Assert.That(view.Refresh(buffer, "", "All", false), Is.False);
        }
        [Test] public void ExportAndExistingBoundsRemainIntact() {
            var buffer = new DebugLogBuffer(2, 1024, 128); buffer.Add("a", "stack", LogType.Log); buffer.Add("b", "stack", LogType.Error); buffer.Add("c", "stack", LogType.Exception);
            Assert.That(buffer.Export(), Does.Contain("Dropped: 1").And.Contain("Build:")); Assert.That(buffer.Snapshot().Select(e => e.Message), Is.EqualTo(new[] { "b", "c" }));
            buffer.Clear(); Assert.That(buffer.TextBytes, Is.Zero); Assert.That(buffer.PendingCount, Is.Zero); Assert.That(buffer.Dropped, Is.Zero);
        }

        private static string Multiline() => string.Concat(Enumerable.Repeat("a\r\nb\u0085c\u2028d\u2029", 225));
        private static Dictionary<long, string> Summaries(DebugLogView view) =>
            (Dictionary<long, string>)typeof(DebugLogView).GetField("summaries", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(view);
        [Test] public void ChangedBufferMultilineAllocatesOnlyOneNewSummary() {
            var message = Multiline(); var buffer = new DebugLogBuffer(500, 1048576, 8192);
            for (var i = 0; i < 500; ++i) buffer.Add(message, "", LogType.Log);
            var view = new DebugLogView(); view.Refresh(buffer, "", "All", false);
            for (var i = 0; i < 30; ++i) { buffer.Add(message, "", LogType.Log); view.Refresh(buffer, "", "All", false); }
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 100; ++i) { buffer.Add(message, "", LogType.Log); view.Refresh(buffer, "", "All", false); }
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(view.Rows.Count, Is.EqualTo(258));
            Assert.That(allocated / 100, Is.LessThanOrEqualTo(message.Length * sizeof(char) + 512));
        }
        [Test] public void AppendAndFilterChangesReuseEveryRetainedSummary() {
            var buffer = Buffer(3); buffer.Add("a\nb", "stack", LogType.Log); buffer.Add("a\nb", "stack", LogType.Log); buffer.Add("c\rd", "stack", LogType.Warning);
            var view = new DebugLogView(); view.Refresh(buffer, "", "All", false);
            var originals = view.Rows.ToDictionary(r => r.Entry.Id, r => r.Summary);
            buffer.Add("new\u0085line", "stack", LogType.Error); view.Refresh(buffer, "", "All", false);
            foreach (var row in view.Rows) if (originals.TryGetValue(row.Entry.Id, out var text)) Assert.That(row.Summary, Is.SameAs(text));
            view.Refresh(buffer, "stack", "All", true);
            foreach (var row in view.Rows) if (originals.TryGetValue(row.Entry.Id, out var text)) Assert.That(row.Summary, Is.SameAs(text));
            view.Refresh(buffer, "STACK", "Warning", false);
            Assert.That(view.Rows.Single().Summary, Is.SameAs(originals[view.Rows.Single().Entry.Id]));
        }
        [Test] public void FilterAndCollapseRebuildsAllocateNoCachedSummaries() {
            var buffer = Buffer(); for (var i = 0; i < 32; ++i) buffer.Add("a\r\nb\u0085c\u2028d\u2029", "stack", LogType.Log);
            var view = new DebugLogView(); view.Refresh(buffer, "", "All", false);
            for (var i = 0; i < 30; ++i) { view.Refresh(buffer, "a", "All", true); view.Refresh(buffer, "A", "All", false); }
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 100; ++i) { view.Refresh(buffer, "a", "All", true); view.Refresh(buffer, "A", "All", false); }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }
        [Test] public void SummaryCacheEvictsAcrossFilterOrderClearReplacementAndNull() {
            var buffer = Buffer(3); buffer.Add("old\nrow", "", LogType.Log); buffer.Add("middle\rrow", "", LogType.Warning); buffer.Add("new\u2028row", "", LogType.Error);
            var view = new DebugLogView(); view.Refresh(buffer, "new", "All", false); view.Refresh(buffer, "middle", "All", false); view.Refresh(buffer, "old", "All", false);
            var ids = buffer.Snapshot().Select(e => e.Id).ToArray();
            Assert.That(Summaries(view).Count, Is.EqualTo(3));
            buffer.Add("latest\nrow", "", LogType.Log); view.Refresh(buffer, "nothing matches", "All", false);
            Assert.That(Summaries(view).ContainsKey(ids[0]), Is.False); Assert.That(Summaries(view).Count, Is.EqualTo(2));
            buffer.Clear(); view.Refresh(buffer, "", "All", false); Assert.That(Summaries(view), Is.Empty);
            buffer.Add("after\nclear", "", LogType.Log); view.Refresh(buffer, "", "All", false); var oldId = view.Rows[0].Entry.Id;
            var replacement = Buffer(); replacement.Add("replacement\nrow", "", LogType.Log); view.Refresh(replacement, "", "All", false);
            Assert.That(Summaries(view).Count, Is.EqualTo(1)); Assert.That(Summaries(view).ContainsKey(oldId), Is.False);
            view.Refresh(null, "", "All", false); Assert.That(Summaries(view), Is.Empty);
        }
        [Test] public void LongAppendStormKeepsCacheInsideRetainedTextBudget() {
            var buffer = new DebugLogBuffer(17, 4096, 512); var view = new DebugLogView();
            for (var i = 0; i < 2500; ++i) {
                buffer.Add(i + "\r\n" + new string('x', 200), "stack\nline", (LogType)(i % 5));
                view.Refresh(buffer, i % 7 == 0 ? "nothing matches" : "", "All", i % 3 == 0);
                var snapshot = buffer.Snapshot(); var cache = Summaries(view);
                Assert.That(cache.Count, Is.LessThanOrEqualTo(snapshot.Length));
                Assert.That(cache.Keys.All(id => snapshot.Any(e => e.Id == id)), Is.True);
                Assert.That(cache.Values.Sum(text => text.Length * sizeof(char)), Is.LessThanOrEqualTo(buffer.TextBytes));
            }
        }
        [Test] public void UnopenedViewDoesNoSummaryWorkOrBufferCopies() {
            var buffer = Buffer(); var view = new DebugLogView(); const string message = "a\r\nb\u0085c\u2028d\u2029";
            for (var i = 0; i < 100; ++i) buffer.Add(message, "", LogType.Log);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 10000; ++i) buffer.Add(message, "", LogType.Log);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.Zero); Assert.That(buffer.PendingCount, Is.EqualTo(64));
            Assert.That(Summaries(view), Is.Empty); Assert.That(view.Rows, Is.Empty);
        }
        [Test] public void MultilineDetailsAndExportKeepAllCharacters() {
            var message = Multiline(); const string stack = "FrameA\r\nFrameB\u0085FrameC\u2028FrameD\u2029";
            var buffer = new DebugLogBuffer(500, 1048576, 8192); buffer.Add(message, stack, LogType.Exception);
            var view = new DebugLogView(); view.Refresh(buffer, "frameb", "Errors", true);
            var entry = view.Rows.Single().Entry;
            Assert.That(entry.Message, Is.SameAs(message)); Assert.That(entry.Stack, Is.SameAs(stack));
            Assert.That(view.Rows.Single().Summary, Is.EqualTo(string.Concat(Enumerable.Repeat("a  b c d ", 225))));
            // This is the unchanged console copy-details composition, using the full entry.
            Assert.That(entry.Message + "\n\n" + entry.Stack, Is.EqualTo(message + "\n\n" + stack));
            Assert.That(buffer.Export(), Does.Contain(message + "\n" + stack));
        }
    }
}