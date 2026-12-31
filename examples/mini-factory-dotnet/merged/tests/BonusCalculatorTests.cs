using Xunit;

namespace CoffeeShop.Tests;

public class BonusCalculatorTests
{
    [Theory]
    [InlineData(21, 2)]
    [InlineData(25, 3)]
    [InlineData(35, 4)]
    public void PointsForAmount(int amountUah, int expected) =>
        Assert.Equal(expected, BonusCalculator.PointsFor(amountUah));

    [Theory]
    [InlineData(1000, 100)]
    [InlineData(1010, 100)]
    [InlineData(2140, 100)]
    public void PointsForAmountIsCappedPerReceipt(int amountUah, int expected) =>
        Assert.Equal(expected, BonusCalculator.PointsFor(amountUah));
}
