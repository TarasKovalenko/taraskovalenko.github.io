using Xunit;

namespace CoffeeShop.Tests;

public class CheckoutTests
{
    public static TheoryData<int, MenuItem[], decimal, int> SixthStampRows() => new()
    {
        // Requirements doc, example row 1: 5 stamps + Espresso reaches six.
        { 5, [Menu.Espresso], 0m, 0 },
        // Requirements doc, example row 3: 4 stamps + Espresso, Latte reaches six; Espresso is cheapest.
        { 4, [Menu.Espresso, Menu.Latte], 75m, 0 },
    };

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
        Assert.Equal(80m, receipt.TotalUah);
    }

    [Fact]
    public void R2_EachCoffeeAddsOneStampAndStampsCarryOver()
    {
        var card = new CustomerCard("Olena");

        Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);
        Assert.Equal(2, card.Stamps);

        Checkout.Pay(card, [Menu.Espresso]);
        Assert.Equal(3, card.Stamps);
    }

    [Theory]
    [MemberData(nameof(SixthStampRows))]
    public void R3_SixthStampGivesCheapestCoffeeFree(
        int stampsBefore, MenuItem[] items, decimal expectedToPay, int expectedStamps)
    {
        var card = new CustomerCard("Olena") { Stamps = stampsBefore };

        var receipt = Checkout.Pay(card, items);

        Assert.Equal(Menu.Espresso, Assert.Single(receipt.FreeItems));
        Assert.Equal(expectedToPay, receipt.TotalUah);
        Assert.Equal(expectedStamps, card.Stamps);
    }

    [Fact]
    public void R4_TwelveCoffeesGiveTwoCheapestFree()
    {
        var card = new CustomerCard("Olena");
        MenuItem[] items =
        [
            Menu.Latte, Menu.Latte, Menu.Espresso, Menu.Latte,
            Menu.Latte, Menu.Latte, Menu.Espresso, Menu.Latte,
            Menu.Latte, Menu.Latte, Menu.Espresso, Menu.Latte,
        ];

        var receipt = Checkout.Pay(card, items);

        Assert.Equal(2, receipt.FreeItems.Count);
        Assert.All(receipt.FreeItems, item => Assert.Equal(Menu.Espresso, item));
        Assert.Equal(90m, receipt.DiscountUah);
        Assert.Equal(720m, receipt.TotalUah);
        Assert.Equal(0, card.Stamps);
    }

    [Fact]
    public void R4_ExtraCoffeeAfterRewardLeavesOneStamp()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };

        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte, Menu.Latte]);

        Assert.Equal(Menu.Espresso, Assert.Single(receipt.FreeItems));
        Assert.Equal(150m, receipt.TotalUah);
        Assert.Equal(1, card.Stamps);
    }

    [Fact]
    public void R5_FreeCoffeeGivesNoPoints()
    {
        var card = new CustomerCard("Olena") { Stamps = 5 };

        var receipt = Checkout.Pay(card, [Menu.Espresso]);

        Assert.Equal(0m, receipt.TotalUah);
        Assert.Equal(0m, receipt.PointsEarned);
        Assert.Equal(0m, card.Points);
    }

    [Fact]
    public void R6_ReceiptEarnsAtMost100Points()
    {
        var card = new CustomerCard("Olena");
        var officeOrder = new MenuItem("Office order", 2140m, ItemKind.Coffee);

        var receipt = Checkout.Pay(card, [officeOrder]);

        Assert.Equal(2140m, receipt.TotalUah);
        Assert.Equal(100m, receipt.PointsEarned);
        Assert.Equal(100m, card.Points);
    }

    [Fact]
    public void R5_PointsCountFromPaidAmount()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };

        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);

        Assert.Equal(75m, receipt.TotalUah);
        Assert.Equal(8m, receipt.PointsEarned);
        Assert.Equal(8m, card.Points);
    }

    public static TheoryData<string, bool> HappyHourBoundaryRows() => new()
    {
        { "14:59:59.9999999", false },
        { "15:00:00", true },
        { "16:59:59.9999999", true },
        { "17:00:00", false },
    };

    [Theory]
    [MemberData(nameof(HappyHourBoundaryRows))]
    public void R6_HappyHourBoundaries(string time, bool doubled)
    {
        var card = new CustomerCard("Olena");
        var at = TimeOnly.ParseExact(time, ["HH:mm:ss", "HH:mm:ss.fffffff"]);

        var receipt = Checkout.Pay(card, [Menu.Latte], at);

        Assert.Equal(75m, receipt.TotalUah);
        Assert.Equal(doubled ? 16m : 8m, receipt.PointsEarned);
        Assert.Equal(doubled ? 16m : 8m, card.Points);
    }

    [Fact]
    public void R6_TimeLessPayGivesNormalPoints()
    {
        var card = new CustomerCard("Olena");

        var receipt = Checkout.Pay(card, [Menu.Latte]);

        Assert.Equal(8m, receipt.PointsEarned);
        Assert.Equal(8m, card.Points);
    }

    [Fact]
    public void R6_HappyHourDoublesPointsAfterRounding()
    {
        // 75 paid: rounds to 8 points, doubled to 16, not 15.
        var card = new CustomerCard("Olena");

        var receipt = Checkout.Pay(card, [Menu.Latte], new TimeOnly(15, 30));

        Assert.Equal(75m, receipt.TotalUah);
        Assert.Equal(16m, receipt.PointsEarned);
        Assert.Equal(16m, card.Points);
    }

    [Fact]
    public void R6_HappyHourFreeCoffeeStillGivesNoPoints()
    {
        var card = new CustomerCard("Olena") { Stamps = 5 };

        var receipt = Checkout.Pay(card, [Menu.Espresso], new TimeOnly(15, 0));

        Assert.Equal(Menu.Espresso, Assert.Single(receipt.FreeItems));
        Assert.Equal(0m, receipt.TotalUah);
        Assert.Equal(0m, receipt.PointsEarned);
        Assert.Equal(0m, card.Points);
        Assert.Equal(0, card.Stamps);
    }

    [Fact]
    public void R6_HappyHourDoesNotChangeStamps()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };

        Checkout.Pay(card, [Menu.Espresso, Menu.Latte], new TimeOnly(16, 0));

        Assert.Equal(0, card.Stamps);
    }
}
