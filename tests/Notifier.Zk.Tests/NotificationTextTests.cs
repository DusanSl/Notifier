using Notifier.Zk.Logic;

namespace Notifier.Zk.Tests;

public class NotificationTextTests
{
    [Theory]
    [InlineData(1, "Danas ističe rok: 1 zadatak")]
    [InlineData(2, "Danas ističe rok: 2 zadatka")]
    [InlineData(5, "Danas ističe rok: 5 zadataka")]
    [InlineData(11, "Danas ističe rok: 11 zadataka")]
    [InlineData(12, "Danas ističe rok: 12 zadataka")]
    [InlineData(21, "Danas ističe rok: 21 zadatak")]
    [InlineData(22, "Danas ističe rok: 22 zadatka")]
    public void DailySummary_UsesCorrectNoun(int count, string expected)
    {
        var decision = new NotificationDecision(NotificationKind.DailySummary, count);

        Assert.Equal(expected, NotificationText.For(decision));
    }

    [Fact]
    public void NewItems_ShowsNumber()
    {
        var decision = new NotificationDecision(NotificationKind.NewItems, 2);

        Assert.Equal("Novih zadataka kojima danas ističe rok: 2", NotificationText.For(decision));
    }

    [Fact]
    public void None_HasNoText()
    {
        Assert.Null(NotificationText.For(new NotificationDecision(NotificationKind.None, 0)));
    }
}