using Notifier.Core.Logic;
using Notifier.MiniBiz.Logic;

namespace Notifier.MiniBiz.Tests;

public class MiniBizPolicyTests
{
    private static NotificationDecision Check(MiniBizPolicy policy, params long[] ids) =>
        policy.Evaluate(ids.Length, ids);

    private static NotificationDecision NewItems(int count) => new(NotificationKind.NewItems, count);

    [Fact]
    public void NothingSaved_WithInvoices_ReportsOneSummary()
    {
        var policy = new MiniBizPolicy(null);

        Assert.Equal(new NotificationDecision(NotificationKind.Summary, 3), Check(policy, 201, 202, 203));
        Assert.Equal(NotificationDecision.Silent, Check(policy, 201, 202, 203));
    }

    [Fact]
    public void NothingSaved_WithoutInvoices_IsSilent_AndNextInvoiceIsNew()
    {
        var policy = new MiniBizPolicy(null);

        Assert.Equal(NotificationDecision.Silent, Check(policy));
        Assert.Equal(NewItems(1), Check(policy, 201));
    }

    [Fact]
    public void SameCount_WithReplacedInvoice_ReportsOneNew()
    {
        var policy = new MiniBizPolicy(new long[] { 101, 102, 103 });

        Assert.Equal(NewItems(1), Check(policy, 102, 103, 104));
        Assert.Equal(NotificationDecision.Silent, Check(policy, 102, 103, 104));
    }

    [Fact]
    public void ResolvedInvoice_IsSilent()
    {
        var policy = new MiniBizPolicy(new long[] { 201, 202 });

        Assert.Equal(NotificationDecision.Silent, Check(policy, 202));
        Assert.Equal(NotificationDecision.Silent, Check(policy));
    }

    [Fact]
    public void SavedInvoices_AreNotReportedAgain_ButNewOnesAre()
    {
        Assert.Equal(NotificationDecision.Silent, Check(new MiniBizPolicy(new long[] { 201, 202 }), 201, 202));
        Assert.Equal(NewItems(2), Check(new MiniBizPolicy(new long[] { 201, 202 }), 201, 202, 203, 204));
        Assert.Equal(NewItems(1), Check(new MiniBizPolicy(Array.Empty<long>()), 201));
    }
}
