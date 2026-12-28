using Xunit;

namespace CoffeeShop.Tests;

public class RefundTests
{
    // Requirements doc, examples table: stamps before, receipt items, returned item, money back, stamps after, points after.
    public static TheoryData<int, MenuItem[], MenuItem, decimal, int, decimal> SpecExampleRows() => new()
    {
        { 0, [Menu.Latte], Menu.Latte, 75m, 0, 0m },
        { 4, [Menu.Espresso, Menu.Latte], Menu.Latte, 30m, 5, 5m },
        { 4, [Menu.Espresso, Menu.Latte], Menu.Espresso, 0m, 5, 8m },
    };

    [Fact]
    public void F1_RefundLeavesCardAsIfItemWasNeverBought()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);

        Checkout.Refund(card, receipt, Menu.Latte);

        var reference = new CustomerCard("Olena") { Stamps = 4 };
        Checkout.Pay(reference, [Menu.Espresso]);
        Assert.Equal(reference.Stamps, card.Stamps);
        Assert.Equal(reference.Points, card.Points);
    }

    [Theory]
    [MemberData(nameof(SpecExampleRows))]
    public void F2_F3_SpecExampleRowsHold(
        int stampsBefore, MenuItem[] items, MenuItem returned,
        decimal expectedMoneyBack, int expectedStamps, decimal expectedPoints)
    {
        var card = new CustomerCard("Olena") { Stamps = stampsBefore };
        var receipt = Checkout.Pay(card, items);

        var result = Checkout.Refund(card, receipt, returned);

        Assert.Equal(expectedMoneyBack, result.MoneyBackUah);
        Assert.Equal(expectedStamps, card.Stamps);
        Assert.Equal(expectedPoints, card.Points);
    }

    [Fact]
    public void F2_MoneyBackIsOldTotalMinusNewTotal()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);

        var result = Checkout.Refund(card, receipt, Menu.Latte);

        Assert.Equal(receipt.TotalUah - result.Receipt.TotalUah, result.MoneyBackUah);
        Assert.Equal(30m, result.MoneyBackUah);
    }

    [Fact]
    public void F2_FreeCoffeeGivesNothingBack()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);
        Assert.Equal(Menu.Espresso, Assert.Single(receipt.FreeItems));

        var result = Checkout.Refund(card, receipt, Menu.Espresso);

        Assert.Equal(0m, result.MoneyBackUah);
    }

    [Fact]
    public void F2_PaidCopyOfCoffeeIsRefundedAsPaidWhenFreeCopyIsAlsoOnReceipt()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Espresso, Menu.Latte]);
        Assert.Equal(Menu.Espresso, Assert.Single(receipt.FreeItems));

        var result = Checkout.Refund(card, receipt, Menu.Espresso);

        Assert.Equal(45m, result.MoneyBackUah);
        Assert.Equal(75m, result.Receipt.TotalUah);
    }

    [Fact]
    public void F3_StampsAndPointsFollowNewReceipt()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);
        Assert.Equal(8m, card.Points);

        var result = Checkout.Refund(card, receipt, Menu.Latte);

        Assert.Equal(5, card.Stamps);
        Assert.Equal(5m, card.Points);
        Assert.Equal(5m, result.Receipt.PointsEarned);
        Assert.Equal(45m, result.Receipt.TotalUah);
    }

    [Fact]
    public void F4_ReturnedReceiptCanBeRefundedAgain()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Latte, Menu.Latte]);

        var first = Checkout.Refund(card, receipt, Menu.Latte);
        var second = Checkout.Refund(card, first.Receipt, Menu.Latte);

        Assert.Equal(75m, first.MoneyBackUah);
        Assert.Equal(75m, second.MoneyBackUah);
        Assert.Empty(second.Receipt.Items);
        Assert.Equal(0m, card.Points);
        Assert.Equal(0, card.Stamps);
    }

    [Fact]
    public void F5_ItemNotOnReceiptIsRefused()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Latte]);

        Assert.Throws<InvalidOperationException>(() => Checkout.Refund(card, receipt, Menu.Espresso));
    }

    [Fact]
    public void F5_RefusedRefundChangesNothingOnCard()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);
        var stamps = card.Stamps;
        var points = card.Points;

        Assert.Throws<InvalidOperationException>(() => Checkout.Refund(card, receipt, Menu.Cocoa));

        Assert.Equal(stamps, card.Stamps);
        Assert.Equal(points, card.Points);
        Assert.Same(receipt, card.Last!.Receipt);
    }

    [Fact]
    public void F7_FoodIsRefused()
    {
        var card = new CustomerCard("Olena") { Stamps = 2 };
        var receipt = Checkout.Pay(card, [Menu.Latte, Menu.Croissant]);
        var stamps = card.Stamps;
        var points = card.Points;

        Assert.Throws<InvalidOperationException>(() => Checkout.Refund(card, receipt, Menu.Croissant));

        Assert.Equal(stamps, card.Stamps);
        Assert.Equal(points, card.Points);
        Assert.Same(receipt, card.Last!.Receipt);
    }

    [Fact]
    public void F7_DrinkIsStillRefunded()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Cocoa, Menu.Croissant]);

        var result = Checkout.Refund(card, receipt, Menu.Cocoa);

        Assert.Equal(80m, result.MoneyBackUah);
        Assert.Equal([Menu.Croissant], result.Receipt.Items);
    }

    [Fact]
    public void F6_OlderReceiptIsRefused()
    {
        var card = new CustomerCard("Olena");
        var older = Checkout.Pay(card, [Menu.Latte]);
        Checkout.Pay(card, [Menu.Espresso]);
        var stamps = card.Stamps;
        var points = card.Points;

        Assert.Throws<InvalidOperationException>(() => Checkout.Refund(card, older, Menu.Latte));

        Assert.Equal(stamps, card.Stamps);
        Assert.Equal(points, card.Points);
    }
}
