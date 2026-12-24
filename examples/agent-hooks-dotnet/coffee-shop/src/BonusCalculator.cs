namespace CoffeeShop;

public static class BonusCalculator
{
    public static decimal PointsFor(decimal amountUah)
    {
        var points = amountUah / 10m;
        return Math.Round(points, MidpointRounding.AwayFromZero);
    }
}
