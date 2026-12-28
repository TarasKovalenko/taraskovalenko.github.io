namespace CoffeeShop;

public sealed class CustomerCard(string owner)
{
    public string Owner { get; } = owner;

    public decimal Points { get; set; }

    public int Stamps { get; set; }
}

public sealed record Receipt(
    decimal TotalUah,
    decimal PointsEarned,
    decimal DiscountUah,
    IReadOnlyList<MenuItem> FreeItems);

public sealed record RefundResult(decimal MoneyBackUah, Receipt Receipt);

public static class Checkout
{
    public const int StampsPerReward = 6;

    public static Receipt Pay(CustomerCard card, IReadOnlyList<MenuItem> items)
    {
        var gross = items.Sum(item => item.PriceUah);

        // Stable sort: among equally priced coffees, the first one in the receipt is free.
        var coffees = items
            .Where(item => item.Kind == ItemKind.Coffee)
            .OrderBy(item => item.PriceUah)
            .ToList();

        var stamps = card.Stamps + coffees.Count;
        var rewards = Math.Min(stamps / StampsPerReward, coffees.Count);
        var freeItems = coffees.Take(rewards).ToList();

        var discount = freeItems.Sum(item => item.PriceUah);
        var total = gross - discount;
        var points = BonusCalculator.PointsFor(total);

        card.Stamps = stamps % StampsPerReward;
        card.Points += points;

        return new Receipt(total, points, discount, freeItems);
    }

    /// <summary>Takes one item back. Returns the money for the customer and the receipt without the item.</summary>
    /// <exception cref="InvalidOperationException">The item cannot be returned.</exception>
    public static RefundResult Refund(CustomerCard card, Receipt receipt, MenuItem item) =>
        throw new NotImplementedException();
}
