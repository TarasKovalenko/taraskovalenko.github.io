using Xunit;

namespace CoffeeShop.Tests;

public class RefundTests
{
    [Fact]
    public void ReturnedDrinkGivesBackItsPrice()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Cocoa]);

        var result = Checkout.Refund(card, receipt, Menu.Cocoa);

        Assert.Equal(80m, result.MoneyBackUah);
        Assert.Equal(0m, result.Receipt.TotalUah);
        Assert.Equal(0m, result.Receipt.PointsEarned);
        Assert.Empty(result.Receipt.Items);
        Assert.Equal(0m, card.Points);
    }

    [Fact]
    public void ReturnedItemIsRemovedAndTotalsAreRecalculated()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Latte, Menu.Croissant]);
        Assert.Equal(14m, card.Points);

        var result = Checkout.Refund(card, receipt, Menu.Latte);

        Assert.Equal(75m, result.MoneyBackUah);
        Assert.Equal(65m, result.Receipt.TotalUah);
        // PointsFor(65) = 6.5, rounded away from zero to 7.
        Assert.Equal(7m, result.Receipt.PointsEarned);
        Assert.Equal([Menu.Croissant], result.Receipt.Items);
        Assert.Equal(7m, card.Points);
    }

    [Fact]
    public void ReturnedCoffeeTakesBackItsStamp()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);
        Assert.Equal(2, card.Stamps);

        Checkout.Refund(card, receipt, Menu.Latte);

        Assert.Equal(1, card.Stamps);
    }

    [Fact]
    public void ReturnedDrinkKeepsStamps()
    {
        var card = new CustomerCard("Olena") { Stamps = 3 };
        var receipt = Checkout.Pay(card, [Menu.Tea]);

        Checkout.Refund(card, receipt, Menu.Tea);

        Assert.Equal(3, card.Stamps);
    }

    [Fact]
    public void ReturningPaidLatteMakesEspressoPaidAgain()
    {
        // 4 stamps + Espresso + Latte: the sixth stamp makes the Espresso free (receipt 75).
        // Without the Latte the Espresso is the fifth coffee and has to be paid: 45.
        var card = new CustomerCard("Olena") { Stamps = 4 };
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);
        Assert.Equal(75m, receipt.TotalUah);

        var result = Checkout.Refund(card, receipt, Menu.Latte);

        Assert.Equal(30m, result.MoneyBackUah);
        Assert.Equal(45m, result.Receipt.TotalUah);
        Assert.Empty(result.Receipt.FreeItems);
        Assert.Equal(5, card.Stamps);
        Assert.Equal(5m, card.Points);
    }

    [Fact]
    public void ReturningFreeEspressoGivesZeroBackAndKeepsLattePaid()
    {
        // 4 stamps + Espresso + Latte: Espresso is free. Without it the Latte is still paid, 5 stamps.
        var card = new CustomerCard("Olena") { Stamps = 4 };
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);

        var result = Checkout.Refund(card, receipt, Menu.Espresso);

        Assert.Equal(0m, result.MoneyBackUah);
        Assert.Equal(75m, result.Receipt.TotalUah);
        Assert.Empty(result.Receipt.FreeItems);
        Assert.Equal(5, card.Stamps);
        Assert.Equal(8m, card.Points);
    }

    [Fact]
    public void ReturningLatteThenEspressoRestoresCardAndRefundsWholePurchase()
    {
        var card = new CustomerCard("Olena") { Stamps = 4 };
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte]);

        var first = Checkout.Refund(card, receipt, Menu.Latte);
        var second = Checkout.Refund(card, first.Receipt, Menu.Espresso);

        Assert.Equal(30m, first.MoneyBackUah);
        Assert.Equal(45m, second.MoneyBackUah);
        Assert.Equal(75m, first.MoneyBackUah + second.MoneyBackUah);
        Assert.Equal(4, card.Stamps);
        Assert.Equal(0m, card.Points);
    }

    [Fact]
    public void ReturningFreeEspressoCanMakeRemainingLatteFree()
    {
        // 5 stamps + Latte + Espresso: the Espresso is the sixth coffee and free, the Latte is paid (75).
        // Without the free Espresso the Latte is the sixth coffee and becomes free.
        var card = new CustomerCard("Olena") { Stamps = 5 };
        var receipt = Checkout.Pay(card, [Menu.Latte, Menu.Espresso]);
        Assert.Equal(75m, receipt.TotalUah);

        var result = Checkout.Refund(card, receipt, Menu.Espresso);

        Assert.Equal(75m, result.MoneyBackUah);
        Assert.Equal(0m, result.Receipt.TotalUah);
        Assert.Equal(Menu.Latte, Assert.Single(result.Receipt.FreeItems));
        Assert.Equal(0, card.Stamps);
        Assert.Equal(0m, card.Points);
    }

    [Fact]
    public void FoodCannotBeReturned()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Croissant, Menu.Tea]);

        var stampsBefore = card.Stamps;

        Assert.Throws<InvalidOperationException>(() => Checkout.Refund(card, receipt, Menu.Croissant));
        Assert.Equal(stampsBefore, card.Stamps);
        Assert.Equal(115m, receipt.TotalUah);
        Assert.Equal(2, receipt.Items.Count);
        // PointsFor(115) = 11.5, rounded away from zero to 12.
        Assert.Equal(12m, card.Points);
    }

    [Fact]
    public void ItemNotOnReceiptCannotBeReturned()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Tea]);

        Assert.Throws<InvalidOperationException>(() => Checkout.Refund(card, receipt, Menu.Cocoa));
        Assert.Equal(5m, card.Points);
    }

    [Fact]
    public void PaidCopyOfDuplicateCoffeeCanBeReturned()
    {
        // Two Espressos, 5 stamps: one is free (the sixth stamp), the other is paid (45).
        var card = new CustomerCard("Olena") { Stamps = 5 };
        var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Espresso]);
        Assert.Equal(45m, receipt.TotalUah);

        var result = Checkout.Refund(card, receipt, Menu.Espresso);

        Assert.Equal(45m, result.MoneyBackUah);
        Assert.Equal(0m, result.Receipt.TotalUah);
        Assert.Equal(Menu.Espresso, Assert.Single(result.Receipt.FreeItems));
        Assert.Equal(Menu.Espresso, Assert.Single(result.Receipt.Items));
    }

    [Fact]
    public void OnlyLatestReceiptCanBeRefunded()
    {
        var card = new CustomerCard("Olena");
        var older = Checkout.Pay(card, [Menu.Latte]);
        Checkout.Pay(card, [Menu.Tea]);
        var stampsBefore = card.Stamps;
        var pointsBefore = card.Points;

        Assert.Throws<InvalidOperationException>(() => Checkout.Refund(card, older, Menu.Latte));

        Assert.Equal(stampsBefore, card.Stamps);
        Assert.Equal(pointsBefore, card.Points);
        Assert.Equal(13m, card.Points);
    }

    [Fact]
    public void ReceiptCannotBeRefundedTwice()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Cocoa, Menu.Tea]);
        Checkout.Refund(card, receipt, Menu.Cocoa);
        var pointsAfterFirst = card.Points;

        Assert.Throws<InvalidOperationException>(() => Checkout.Refund(card, receipt, Menu.Tea));

        Assert.Equal(pointsAfterFirst, card.Points);
    }

    [Fact]
    public void RefundDoesNotChangeTheOriginalReceipt()
    {
        var card = new CustomerCard("Olena");
        var receipt = Checkout.Pay(card, [Menu.Latte, Menu.Croissant]);

        Checkout.Refund(card, receipt, Menu.Latte);

        Assert.Equal(140m, receipt.TotalUah);
        Assert.Equal(2, receipt.Items.Count);
    }
}
