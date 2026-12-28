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
}
