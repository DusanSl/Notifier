using Notifier.Core.Logic;
using Notifier.MiniBiz.Logic;

namespace Notifier.MiniBiz.Tests;

public class InvoiceTextTests
{
    [Theory]
    [InlineData(0, "Nema faktura na čekanju")]
    [InlineData(1, "1 faktura čeka odluku")]
    [InlineData(2, "2 fakture čekaju odluku")]
    [InlineData(4, "4 fakture čekaju odluku")]
    [InlineData(5, "5 faktura čeka odluku")]
    [InlineData(11, "11 faktura čeka odluku")]
    [InlineData(12, "12 faktura čeka odluku")]
    [InlineData(21, "21 faktura čeka odluku")]
    [InlineData(22, "22 fakture čekaju odluku")]
    [InlineData(112, "112 faktura čeka odluku")]
    public void Waiting_UsesCorrectPlural(int count, string expected)
    {
        Assert.Equal(expected, InvoiceText.Waiting(count));
    }

    [Theory]
    [InlineData(NotificationKind.NewItems, 1, 3, "1 nova faktura čeka odluku. Ukupno na čekanju: 3.")]
    [InlineData(NotificationKind.NewItems, 2, 5, "2 nove fakture čekaju odluku. Ukupno na čekanju: 5.")]
    [InlineData(NotificationKind.NewItems, 5, 5, "5 novih faktura čeka odluku. Ukupno na čekanju: 5.")]
    [InlineData(NotificationKind.Summary, 3, 3, "3 fakture čekaju odluku.")]
    [InlineData(NotificationKind.None, 0, 3, null)]
    public void Notification_DescribesDecision(NotificationKind kind, int count, int total, string? expected)
    {
        Assert.Equal(expected, InvoiceText.ForNotification(new NotificationDecision(kind, count), total));
    }
}
