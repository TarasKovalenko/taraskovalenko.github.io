namespace CoffeeShop.Tests;

public class BonusCalculatorTests
{
    [Fact]
    public void Gives_four_points_for_35_uah() =>
        Assert.Equal(4m, BonusCalculator.PointsFor(35m));
}
