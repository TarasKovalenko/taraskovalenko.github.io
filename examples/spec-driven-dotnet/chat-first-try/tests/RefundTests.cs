using Xunit;

namespace CoffeeShop.Tests;

public class RefundTests
{
    [Fact]
    public void DrinkRefundReturnsItsPriceAndRemovesItFromReceipt()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Cocoa, Menu.Croissant]);
        Assert.Equal(15m, card.Points);

        var result = Checkout.Refund(card, receipt, Menu.Cocoa);

        Assert.Equal(80m, result.MoneyBackUah);
        Assert.Equal(65m, result.Receipt.TotalUah);
        Assert.Equal(7m, result.Receipt.PointsEarned);
        Assert.Equal(0m, result.Receipt.DiscountUah);
        Assert.Empty(result.Receipt.FreeItems);
        Assert.Equal(Menu.Croissant, Assert.Single(result.Receipt.Items));
        Assert.Equal(7m, card.Points);
    }

    [Fact]
    public void CoffeeRefundWithoutRewardGivesBackStampAndPoints()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Latte, Menu.Espresso]);
        Assert.Equal(2, card.Stamps);

        var result = Checkout.Refund(card, receipt, Menu.Latte);

        Assert.Equal(75m, result.MoneyBackUah);
        Assert.Equal(45m, result.Receipt.TotalUah);
        Assert.Equal(5m, result.Receipt.PointsEarned);
        Assert.Equal(Menu.Espresso, Assert.Single(result.Receipt.Items));
        Assert.Equal(1, card.Stamps);
        Assert.Equal(5m, card.Points);
    }

    [Fact]
    public void CoffeeStampsNeverGoBelowZero()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Latte]);
        card.Stamps = 0;

        Checkout.Refund(card, receipt, Menu.Latte);

        Assert.Equal(0, card.Stamps);
    }

    [Fact]
    public void DrinkRefundKeepsFreeCoffeeOnReceipt()
    {
        var card = new CustomerCard("Olena") { Stamps = 5 };
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Cocoa]);
        Assert.Equal(80m, receipt.TotalUah);
        Assert.Equal(8m, receipt.PointsEarned);

        var result = Checkout.Refund(card, receipt, Menu.Cocoa);

        Assert.Equal(80m, result.MoneyBackUah);
        Assert.Equal(0m, result.Receipt.TotalUah);
        Assert.Equal(0m, result.Receipt.PointsEarned);
        Assert.Equal(Menu.Espresso, Assert.Single(result.Receipt.FreeItems));
        Assert.Equal(Menu.Espresso, Assert.Single(result.Receipt.Items));
        Assert.Equal(0m, card.Points);
    }

    [Fact]
    public void RefundOfOneOfTwoIdenticalDrinksRemovesOnlyOne()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Tea, Menu.Tea]);

        var result = Checkout.Refund(card, receipt, Menu.Tea);

        Assert.Equal(50m, result.MoneyBackUah);
        Assert.Equal(50m, result.Receipt.TotalUah);
        Assert.Equal(Menu.Tea, Assert.Single(result.Receipt.Items));
    }

    [Fact]
    public void FoodCannotBeRefunded()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Croissant]);

        Assert.Throws<InvalidOperationException>(() => Checkout.Refund(card, receipt, Menu.Croissant));
        Assert.Equal(65m, receipt.TotalUah);
        Assert.Equal(7m, card.Points);
    }

    [Fact]
    public void ItemNotOnReceiptCannotBeRefunded()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Tea]);

        Assert.Throws<InvalidOperationException>(() => Checkout.Refund(card, receipt, Menu.Cocoa));
        Assert.Equal(5m, card.Points);
    }

    [Fact]
    public void FreeCoffeeCannotBeRefunded()
    {
        var card = new CustomerCard("Olena") { Stamps = 5 };
        var receipt = Checkout.Pay(card, [Menu.Espresso]);
        Assert.Single(receipt.FreeItems);

        Assert.Throws<InvalidOperationException>(() => Checkout.Refund(card, receipt, Menu.Espresso));
        Assert.Equal(0, card.Stamps);
    }

    [Fact]
    public void CoffeeCannotBeRefundedFromReceiptThatEarnedReward()
    {
        var card = new CustomerCard("Olena") { Stamps = 5 };
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);
        Assert.Single(receipt.FreeItems);

        Assert.Throws<InvalidOperationException>(() => Checkout.Refund(card, receipt, Menu.Latte));
        Assert.Equal(1, card.Stamps);
    }
}
