using Notifier.MockApi;

namespace Notifier.MiniBiz.Tests;

public class MiniBizStateTests
{
    private readonly MiniBizState _state = new();

    [Fact]
    public void Start_HasThreeInvoices_AndIsAvailable()
    {
        Assert.Equal(new long[] { 201, 202, 203 }, _state.Get().ItemIds);
        Assert.True(_state.Get().Available);
    }

    [Fact]
    public void Resolve_RemovesInvoice_OnlyOnce()
    {
        Assert.True(_state.Resolve(202));
        Assert.False(_state.Resolve(202));
        Assert.Equal(new long[] { 201, 203 }, _state.Get().ItemIds);
    }

    [Fact]
    public void Add_NeverReusesId_EvenWhenLastInvoiceIsResolved()
    {
        Assert.Equal(204, _state.Add());
        _state.Resolve(204);

        Assert.Equal(205, _state.Add());
    }

    [Fact]
    public void Replace_KeepsCount()
    {
        Assert.Equal(ReplaceResult.Ok, _state.Replace(201, 210));

        Assert.Equal(new long[] { 202, 203, 210 }, _state.Get().ItemIds);
        Assert.Equal(211, _state.Add());
    }

    [Fact]
    public void Replace_RejectsBadArguments()
    {
        Assert.Equal(ReplaceResult.ItemNotFound, _state.Replace(999, 204));
        Assert.Equal(ReplaceResult.ItemAlreadyExists, _state.Replace(201, 202));
        Assert.Equal(ReplaceResult.InvalidArguments, _state.Replace(201, 201));
        Assert.Equal(new long[] { 201, 202, 203 }, _state.Get().ItemIds);
    }

    [Fact]
    public void Reset_RestoresInvoicesAndAvailability()
    {
        _state.Add();
        _state.SetAvailability(false);

        _state.Reset();

        Assert.True(_state.Get().Available);
        Assert.Equal(new long[] { 201, 202, 203 }, _state.Get().ItemIds);
    }

    [Fact]
    public void Page_ShowsInvoicesAndState()
    {
        var page = MiniBizPage.Build(new MiniBizSnapshot(true, new long[] { 201, 202 }));
        Assert.Contains("Fakture koje čekaju odluku: 2", page);
        Assert.Contains("Faktura #202", page);

        var emptyOffline = MiniBizPage.Build(new MiniBizSnapshot(false, Array.Empty<long>()));
        Assert.Contains("Nema faktura", emptyOffline);
        Assert.Contains("503", emptyOffline);
    }
}
