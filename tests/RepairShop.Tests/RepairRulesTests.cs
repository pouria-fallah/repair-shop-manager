using RepairShop.Domain;
using RepairShop.Web.Models;
using Xunit;

namespace RepairShop.Tests;

public sealed class RepairRulesTests
{
    [Theory]
    [InlineData(RepairStatus.Received, false, RepairStatus.Diagnosing, RepairStatus.Cancelled)]
    [InlineData(RepairStatus.Diagnosing, false, RepairStatus.InProgress, RepairStatus.Cancelled)]
    [InlineData(RepairStatus.InProgress, false, RepairStatus.Ready, RepairStatus.Cancelled)]
    [InlineData(RepairStatus.Ready, false, RepairStatus.InProgress)]
    [InlineData(RepairStatus.Ready, true, RepairStatus.Delivered)]
    [InlineData(RepairStatus.Delivered, true)]
    [InlineData(RepairStatus.Cancelled, false)]
    public void NextStatusesMatchWorkflow(RepairStatus status, bool hasInvoice, params RepairStatus[] expected) =>
        Assert.Equal(expected, RepairRules.NextStatuses(status, hasInvoice));

    [Fact]
    public void DeliveryRequiresInvoiceAndExactSettlement()
    {
        Assert.False(RepairRules.CanDeliver(null));
        var invoice = new Invoice { PartsAmount = 320_000, LaborAmount = 80_000 };
        invoice.Payments.Add(new Payment { Amount = 350_000 });
        Assert.Equal(50_000, invoice.Balance);
        Assert.False(RepairRules.CanDeliver(invoice));

        invoice.Payments.Add(new Payment { Amount = 50_000 });
        Assert.True(RepairRules.CanDeliver(invoice));
        Assert.True(RepairRules.CanDeliver(new Invoice()));
    }

    [Theory]
    [InlineData(5, -5, 0)]
    [InlineData(5, 2, 7)]
    [InlineData(999_999, 1, 1_000_000)]
    public void StockChangeAcceptsValidBalances(int quantity, int delta, int expected) =>
        Assert.Equal(expected, RepairRules.StockAfterChange(new Part { Quantity = quantity }, delta));

    [Theory]
    [InlineData(0, -1)]
    [InlineData(1_000_000, 1)]
    [InlineData(1_000_000, int.MaxValue)]
    public void StockChangeRejectsInvalidBalances(int quantity, int delta) =>
        Assert.Throws<ShopRuleException>(() => RepairRules.StockAfterChange(new Part { Quantity = quantity }, delta));

    [Fact]
    public void PersianDatesAndDigitsCanBeUsedInSearchAndReports()
    {
        Assert.Equal("09123456789", Ui.LatinDigits("۰۹۱۲٣٤۵۶۷۸۹"));
        Assert.True(Ui.TryParsePersianDate("۱۴۰۳/۰۱/۰۱", out var date));
        Assert.Equal(new DateTime(2024, 3, 20), date);
        Assert.False(Ui.TryParsePersianDate("۱۴۰۲/۱۲/۳۰", out _));
        Assert.Equal("۱۲٬۳۴۵", Ui.Number(12_345));
    }
}
