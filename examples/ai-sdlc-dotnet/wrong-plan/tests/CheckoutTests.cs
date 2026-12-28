using Xunit;

namespace CoffeeShop.Tests;

public class CheckoutTests
{
    [Fact]
    public void ReceiptHasTotalAndPoints()
    {
        var card = new CustomerCard("Olena");

        var receipt = Checkout.Pay(card, [Menu.Latte, Menu.Croissant]);

        Assert.Equal(140m, receipt.TotalUah);
        Assert.Equal(14m, receipt.PointsEarned);
        Assert.Equal(14m, card.Points);
    }

    [Fact]
    public void R1_CocoaIsNotCoffee()
    {
        var card = new CustomerCard("Olena") { Stamps = 5 };

        var receipt = Checkout.Pay(card, [Menu.Cocoa]);

        Assert.Equal(5, card.Stamps);
        Assert.Empty(receipt.FreeItems);
    }

    [Fact]
    public void R1_TeaIsNotCoffee()
    {
        var card = new CustomerCard("Olena") { Stamps = 5 };

        var receipt = Checkout.Pay(card, [Menu.Tea]);

        Assert.Equal(5, card.Stamps);
        Assert.Empty(receipt.FreeItems);
    }

    [Fact]
    public void R2_EachCoffeeAddsOneStampAndStampsCarryOver()
    {
        var card = new CustomerCard("Olena");

        Checkout.Pay(card, [Menu.Espresso, Menu.Latte, Menu.Croissant]);
        Assert.Equal(2, card.Stamps);

        Checkout.Pay(card, [Menu.Latte]);
        Assert.Equal(3, card.Stamps);
    }

    [Fact]
    public void R3_SixthStampMakesOneCoffeeFree()
    {
        var card = new CustomerCard("Olena") { Stamps = 5 };

        var receipt = Checkout.Pay(card, [Menu.Espresso]);

        Assert.Equal(0m, receipt.PaidUah);
        Assert.Equal([Menu.Espresso], receipt.FreeItems);
        Assert.Equal(0, card.Stamps);
    }

    [Fact]
    public void R3_FreeCoffeeIsTheCheapestNotTheLastAdded()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };

        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);

        Assert.Equal([Menu.Espresso], receipt.FreeItems);
        Assert.Equal(75m, receipt.PaidUah);
        Assert.Equal(0, card.Stamps);
    }

    [Fact]
    public void R3_ExtraCoffeesAfterRewardKeepTheRemainingStamps()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };

        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte, Menu.Latte]);

        Assert.Equal([Menu.Espresso], receipt.FreeItems);
        Assert.Equal(150m, receipt.PaidUah);
        Assert.Equal(1, card.Stamps);
    }

    [Fact]
    public void R4_TwelveCoffeesGiveTwoCheapestFree()
    {
        var card = new CustomerCard("Olena");
        var items = Enumerable.Repeat(Menu.Latte, 11).Append(Menu.Espresso).ToList();

        var receipt = Checkout.Pay(card, items);

        Assert.Equal(2, receipt.FreeItems.Count);
        Assert.Contains(Menu.Espresso, receipt.FreeItems);
        Assert.Equal(1, receipt.FreeItems.Count(item => item == Menu.Latte));
        Assert.Equal(750m, receipt.PaidUah);
        Assert.Equal(0, card.Stamps);
    }

    [Fact]
    public void R5_FreeCoffeeGivesNoPoints()
    {
        var card = new CustomerCard("Olena") { Stamps = 5 };

        var receipt = Checkout.Pay(card, [Menu.Espresso]);

        Assert.Equal(0m, receipt.PointsEarned);
        Assert.Equal(0m, card.Points);
    }

    [Fact]
    public void R5_PointsAreCountedFromAmountPaid()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };

        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);

        Assert.Equal(75m, receipt.PaidUah);
        Assert.Equal(8m, receipt.PointsEarned);
        Assert.Equal(8m, card.Points);
    }
}
