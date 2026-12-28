namespace CoffeeShop;

public sealed class CustomerCard(string owner)
{
    public string Owner { get; } = owner;

    public decimal Points { get; set; }

    /// <summary>Coffees bought since the last free one (0 to 5).</summary>
    public int CoffeeStamps { get; set; }
}

public sealed record Receipt(decimal TotalUah, decimal PointsEarned, decimal DiscountUah = 0m);

public static class Checkout
{
    /// <summary>Every sixth coffee is free.</summary>
    public const int CoffeesPerFreeOne = 5;

    public static Receipt Pay(CustomerCard card, IReadOnlyList<MenuItem> items)
    {
        var gross = items.Sum(item => item.PriceUah);
        var discount = ApplyLoyalty(card, items);
        var total = gross - discount;
        var points = BonusCalculator.PointsFor(total);
        card.Points += points;

        return new Receipt(total, points, discount);
    }

    // Walks the coffees in order. The sixth coffee on a card (counting across
    // checkouts) is free; the counter then starts again from zero.
    private static decimal ApplyLoyalty(CustomerCard card, IReadOnlyList<MenuItem> items)
    {
        var discount = 0m;
        foreach (var item in items.Where(item => item.Kind == ItemKind.Coffee))
        {
            if (card.CoffeeStamps == CoffeesPerFreeOne)
            {
                discount += item.PriceUah;
                card.CoffeeStamps = 0;
            }
            else
            {
                card.CoffeeStamps++;
            }
        }

        return discount;
    }
}
