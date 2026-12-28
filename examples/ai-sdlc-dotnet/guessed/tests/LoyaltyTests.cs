using Xunit;

namespace CoffeeShop.Tests;

public class LoyaltyTests
{
    [Fact]
    public void FifthCoffeeIsNotFree()
    {
        var card = new CustomerCard("Olena");

        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Espresso, Menu.Espresso, Menu.Espresso, Menu.Espresso]);

        Assert.Equal(225m, receipt.TotalUah);
        Assert.Equal(0m, receipt.DiscountUah);
        Assert.Equal(5, card.CoffeeStamps);
    }

    [Fact]
    public void SixthCoffeeIsFree()
    {
        var card = new CustomerCard("Olena");
        Checkout.Pay(card, [Menu.Espresso, Menu.Espresso, Menu.Espresso, Menu.Espresso, Menu.Espresso]);

        var receipt = Checkout.Pay(card, [Menu.Latte]);

        Assert.Equal(0m, receipt.TotalUah);
        Assert.Equal(75m, receipt.DiscountUah);
        Assert.Equal(0, card.CoffeeStamps);
    }

    [Fact]
    public void CountingRestartsAfterFreeCoffee()
    {
        var card = new CustomerCard("Olena");
        Checkout.Pay(card, [Menu.Latte, Menu.Latte, Menu.Latte, Menu.Latte, Menu.Latte, Menu.Latte]);
        Assert.Equal(0, card.CoffeeStamps);

        var receipt = Checkout.Pay(card, [Menu.Latte, Menu.Latte, Menu.Latte, Menu.Latte, Menu.Latte]);

        Assert.Equal(375m, receipt.TotalUah);
        Assert.Equal(0m, receipt.DiscountUah);
        Assert.Equal(5, card.CoffeeStamps);
    }

    [Fact]
    public void SixthCoffeeInSameCheckoutIsFree()
    {
        var card = new CustomerCard("Olena");

        var receipt = Checkout.Pay(card, Enumerable.Repeat(Menu.Espresso, 6).ToList());

        Assert.Equal(225m, receipt.TotalUah);
        Assert.Equal(45m, receipt.DiscountUah);
        Assert.Equal(0, card.CoffeeStamps);
    }

    [Fact]
    public void SeventhCoffeeStartsNewCycleInSameCheckout()
    {
        var card = new CustomerCard("Olena");

        var receipt = Checkout.Pay(card, Enumerable.Repeat(Menu.Espresso, 7).ToList());

        Assert.Equal(270m, receipt.TotalUah);
        Assert.Equal(45m, receipt.DiscountUah);
        Assert.Equal(1, card.CoffeeStamps);
    }

    [Fact]
    public void NonCoffeeItemsDoNotCountTowardsReward()
    {
        var card = new CustomerCard("Olena");

        var receipt = Checkout.Pay(card,
            [Menu.Cocoa, Menu.Tea, Menu.Croissant, Menu.Espresso, Menu.Espresso, Menu.Espresso, Menu.Espresso, Menu.Espresso]);

        Assert.Equal(0m, receipt.DiscountUah);
        Assert.Equal(5, card.CoffeeStamps);
    }

    [Fact]
    public void FreeCoffeeIsTheNextCoffeeInTheBasketRegardlessOfOtherItems()
    {
        var card = new CustomerCard("Olena");
        Checkout.Pay(card, [Menu.Espresso, Menu.Espresso, Menu.Espresso, Menu.Espresso, Menu.Espresso]);

        var receipt = Checkout.Pay(card, [Menu.Croissant, Menu.Latte, Menu.Espresso]);

        Assert.Equal(65m + 45m, receipt.TotalUah);
        Assert.Equal(75m, receipt.DiscountUah);
    }

    [Fact]
    public void PointsAreEarnedOnAmountActuallyPaid()
    {
        var card = new CustomerCard("Olena");
        var first = Checkout.Pay(card, Enumerable.Repeat(Menu.Latte, 5).ToList());
        Assert.Equal(38m, first.PointsEarned); // 375 UAH -> 37.5 rounds away from zero

        var receipt = Checkout.Pay(card, [Menu.Latte]);

        Assert.Equal(0m, receipt.TotalUah);
        Assert.Equal(0m, receipt.PointsEarned);
        Assert.Equal(38m, card.Points);
    }
}
