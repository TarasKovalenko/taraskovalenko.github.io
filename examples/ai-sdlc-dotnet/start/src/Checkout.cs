namespace CoffeeShop;

public sealed class CustomerCard(string owner)
{
    public string Owner { get; } = owner;

    public decimal Points { get; set; }
}

public sealed record Receipt(decimal TotalUah, decimal PointsEarned);

public static class Checkout
{
    public static Receipt Pay(CustomerCard card, IReadOnlyList<MenuItem> items)
    {
        var total = items.Sum(item => item.PriceUah);
        var points = BonusCalculator.PointsFor(total);
        card.Points += points;

        return new Receipt(total, points);
    }
}
