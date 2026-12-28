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
    IReadOnlyList<MenuItem> FreeItems,
    IReadOnlyList<MenuItem> Items);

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

        return new Receipt(total, points, discount, freeItems, items.ToList());
    }

    /// <summary>Takes one item back. Returns the money for the customer and the receipt without the item.</summary>
    /// <remarks>
    /// Only drinks and coffees can be returned. A free coffee has no money to give back, so it cannot be
    /// returned either. A coffee cannot be returned from a receipt that earned a free coffee, because the
    /// reward would then have to be revoked; that case is refused instead.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The item cannot be returned.</exception>
    public static RefundResult Refund(CustomerCard card, Receipt receipt, MenuItem item)
    {
        if (item.Kind == ItemKind.Food)
            throw new InvalidOperationException("Food cannot be returned.");

        var paidCount = receipt.Items.Count(i => i == item) - receipt.FreeItems.Count(i => i == item);
        if (paidCount <= 0)
            throw new InvalidOperationException("The item was not paid for on this receipt.");

        if (item.Kind == ItemKind.Coffee && receipt.FreeItems.Count > 0)
            throw new InvalidOperationException("A coffee cannot be returned from a receipt that earned a free coffee.");

        var refund = item.PriceUah;
        var remainingItems = receipt.Items.ToList();
        remainingItems.Remove(item);

        var remainingTotal = receipt.TotalUah - refund;
        var remainingPoints = BonusCalculator.PointsFor(remainingTotal);

        card.Points -= receipt.PointsEarned - remainingPoints;
        if (item.Kind == ItemKind.Coffee)
            card.Stamps = Math.Max(0, card.Stamps - 1);

        var remaining = new Receipt(remainingTotal, remainingPoints, receipt.DiscountUah, receipt.FreeItems, remainingItems);
        return new RefundResult(refund, remaining);
    }
}
