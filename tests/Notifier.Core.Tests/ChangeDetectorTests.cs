using Notifier.Core.Logic;

namespace Notifier.Core.Tests;

public class ChangeDetectorTests
{
    [Fact]
    public void FirstCheck_IsBaseline_AndReportsNothing()
    {
        var detector = new ChangeDetector();

        Assert.False(detector.HasBaseline);
        Assert.Empty(detector.Process(new long[] { 101, 102, 103 }));
        Assert.True(detector.HasBaseline);
    }

    [Fact]
    public void SameCount_WithReplacedItem_ReportsOnlyNewItem()
    {
        var detector = new ChangeDetector();
        detector.Process(new long[] { 101, 102, 103 });

        Assert.Equal(new long[] { 104 }, detector.Process(new long[] { 102, 103, 104 }));
    }

    [Fact]
    public void SameOrSmallerSet_ReportsNothing()
    {
        var detector = new ChangeDetector();
        detector.Process(new long[] { 1, 2, 3 });

        Assert.Empty(detector.Process(new long[] { 3, 2, 1 }));
        Assert.Empty(detector.Process(new long[] { 2, 3 }));
    }

    [Fact]
    public void DuplicateIds_AreReportedOnce_InServerOrder()
    {
        var detector = new ChangeDetector();
        detector.Process(new long[] { 1 });

        Assert.Equal(new long[] { 3, 2 }, detector.Process(new long[] { 1, 3, 3, 2, 2 }));
    }

    [Fact]
    public void SavedIds_AreBaseline_SoFirstCheckReportsNewItems()
    {
        var detector = new ChangeDetector(new long[] { 1, 2 });

        Assert.True(detector.HasBaseline);
        Assert.Equal(new long[] { 3 }, detector.Process(new long[] { 1, 2, 3 }));
    }

    [Fact]
    public void EmptySavedIds_AreStillBaseline()
    {
        var detector = new ChangeDetector(Array.Empty<long>());

        Assert.Equal(new long[] { 5 }, detector.Process(new long[] { 5 }));
    }

    [Fact]
    public void Reset_MakesNextCheckBaseline()
    {
        var detector = new ChangeDetector(new long[] { 1, 2 });

        detector.Reset();

        Assert.Empty(detector.Process(new long[] { 2, 3 }));
    }
}
