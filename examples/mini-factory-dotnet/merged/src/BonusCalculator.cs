namespace CoffeeShop;

public static class BonusCalculator
{
    public const decimal MaxPointsPerReceipt = 100m;

    public static decimal PointsFor(decimal amountUah)
    {
        var points = amountUah / 10m;
        var rounded = Math.Round(points, MidpointRounding.AwayFromZero);
        return Math.Min(rounded, MaxPointsPerReceipt);
    }
}
