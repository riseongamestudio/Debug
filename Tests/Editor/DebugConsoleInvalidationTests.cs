using NUnit.Framework;
using UnityEngine;

namespace RiseOn.Debug.Tests {
    public sealed class DebugConsoleInvalidationTests {
        private static DebugLogBuffer Buffer(int capacity = 64) => new(capacity, 8192, 512);

        [Test] public void FilteredOutAppendsUpdateCountersWithoutChangingRows() {
            var buffer = Buffer(); buffer.Add("visible", "stack", LogType.Warning);
            var view = new DebugLogView(); view.Refresh(buffer, "", "Warning", false);
            var rows = view.Rows; var version = view.RowsVersion; var summary = rows[0].Summary;
            for (var i = 0; i < 20; ++i) {
                buffer.Add("excluded", "stack", LogType.Log);
                Assert.That(view.Refresh(buffer, "", "Warning", false), Is.True);
                Assert.That(view.RowsVersion, Is.EqualTo(version));
                Assert.That(view.Rows, Is.SameAs(rows));
                Assert.That(view.Rows[0].Summary, Is.SameAs(summary));
                Assert.That(view.InfoCount, Is.EqualTo(i + 1));
            }
        }

        [Test] public void EquivalentFiltersAndEmptyResultsDoNotChangeRows() {
            var buffer = Buffer(); buffer.Add("ALPHA", "stack", LogType.Warning);
            var view = new DebugLogView(); view.Refresh(buffer, "alpha", "All", false);
            var version = view.RowsVersion;
            view.Refresh(buffer, "ALPHA", "Warning", true);
            Assert.That(view.RowsVersion, Is.EqualTo(version));
            view.Refresh(buffer, "absent", "All", false);
            Assert.That(view.RowsVersion, Is.GreaterThan(version)); version = view.RowsVersion;
            buffer.Add("also excluded", "", LogType.Error); view.Refresh(buffer, "absent", "Errors", true);
            Assert.That(view.RowsVersion, Is.EqualTo(version)); Assert.That(view.Rows, Is.Empty);
        }

        [Test] public void GroupCountsEvictionClearAndReplacementInvalidateRows() {
            var buffer = Buffer(2); buffer.Add("same", "stack", LogType.Log);
            var view = new DebugLogView(); view.Refresh(buffer, "", "All", true);
            var version = view.RowsVersion;
            buffer.Add("same", "stack", LogType.Log); view.Refresh(buffer, "", "All", true);
            Assert.That(view.RowsVersion, Is.GreaterThan(version)); Assert.That(view.Rows[0].Count, Is.EqualTo(2)); version = view.RowsVersion;
            var id = view.Rows[0].Entry.Id;
            buffer.Add("same", "stack", LogType.Log); view.Refresh(buffer, "", "All", true);
            Assert.That(view.RowsVersion, Is.GreaterThan(version)); Assert.That(view.Rows[0].Entry.Id, Is.Not.EqualTo(id)); version = view.RowsVersion;
            var replacement = Buffer(); replacement.Add("same", "stack", LogType.Log); view.Refresh(replacement, "", "All", true);
            Assert.That(view.RowsVersion, Is.GreaterThan(version)); version = view.RowsVersion;
            replacement.Clear(); view.Refresh(replacement, "", "All", true);
            Assert.That(view.RowsVersion, Is.GreaterThan(version)); Assert.That(view.Rows, Is.Empty);
        }

        [Test] public void WarmFilteredStreamDoesNotAllocatePerRefresh() {
            var buffer = Buffer(); for (var i = 0; i < 64; ++i) buffer.Add("excluded", "", LogType.Log);
            var view = new DebugLogView(); view.Refresh(buffer, "", "Warning", false);
            for (var i = 0; i < 100; ++i) { buffer.Add("excluded", "", LogType.Log); view.Refresh(buffer, "", "Warning", false); }
            var version = view.RowsVersion; var before = System.GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 1000; ++i) { buffer.Add("excluded", "", LogType.Log); view.Refresh(buffer, "", "Warning", false); }
            var allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(view.RowsVersion, Is.EqualTo(version)); Assert.That(allocated, Is.Zero);
        }
    }
}