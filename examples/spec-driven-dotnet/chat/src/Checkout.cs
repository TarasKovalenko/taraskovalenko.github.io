namespace CoffeeShop;

public sealed class CustomerCard(string owner)
{
    public string Owner { get; } = owner;

    public decimal Points { get; set; }

    public int Stamps { get; set; }

    /// <summary>The receipt of the card's latest purchase or refund. Only it can be refunded.</summary>
    internal Receipt? LastReceipt { get; set; }
}

public sealed record Receipt(
    decimal TotalUah,
    decimal PointsEarned,
    decimal DiscountUah,
    IReadOnlyList<MenuItem> FreeItems,
    IReadOnlyList<MenuItem> Items,
    int StampsBefore,
    decimal PointsBefore);

public sealed record RefundResult(decimal MoneyBackUah, Receipt Receipt);

public static class Checkout
{
    public const int StampsPerReward = 6;

    public static Receipt Pay(CustomerCard card, IReadOnlyList<MenuItem> items)
    {
        var pricing = Price(card.Stamps, items);

        var receipt = new Receipt(
            pricing.TotalUah,
            pricing.PointsEarned,
            pricing.DiscountUah,
            pricing.FreeItems,
            items.ToList(),
            card.Stamps,
            card.Points);

        card.Stamps = pricing.StampsAfter;
        card.Points += pricing.PointsEarned;
        card.LastReceipt = receipt;

        return receipt;
    }

    /// <summary>
    /// Takes one item back, and reprices the rest of the receipt as if the item had never been bought.
    /// Returns the money for the customer (the drop in the total) and the receipt without the item.
    /// Drinks and coffee can be returned; food cannot. Only the card's latest receipt can be refunded.
    /// </summary>
    /// <exception cref="InvalidOperationException">The item cannot be returned, or the receipt is not the latest.</exception>
    public static RefundResult Refund(CustomerCard card, Receipt receipt, MenuItem item)
    {
        if (item.Kind is not (ItemKind.Drink or ItemKind.Coffee))
            throw new InvalidOperationException($"{item.Kind} cannot be returned; only drinks can.");

        if (!ReferenceEquals(card.LastReceipt, receipt))
            throw new InvalidOperationException("Only the latest receipt can be refunded.");

        var items = receipt.Items.ToList();
        if (!items.Remove(item))
            throw new InvalidOperationException("The item is not on this receipt.");

        var pricing = Price(receipt.StampsBefore, items);
        var moneyBack = receipt.TotalUah - pricing.TotalUah;

        var newReceipt = new Receipt(
            pricing.TotalUah,
            pricing.PointsEarned,
            pricing.DiscountUah,
            pricing.FreeItems,
            items,
            receipt.StampsBefore,
            receipt.PointsBefore);

        card.Stamps = pricing.StampsAfter;
        card.Points = receipt.PointsBefore + pricing.PointsEarned;
        card.LastReceipt = newReceipt;

        return new RefundResult(moneyBack, newReceipt);
    }

    private sealed record Pricing(
        decimal TotalUah,
        decimal DiscountUah,
        IReadOnlyList<MenuItem> FreeItems,
        decimal PointsEarned,
        int StampsAfter);

    /// <summary>Prices a set of items for a card that starts with <paramref name="stampsBefore"/> stamps.</summary>
    private static Pricing Price(int stampsBefore, IReadOnlyList<MenuItem> items)
    {
        var gross = items.Sum(item => item.PriceUah);

        // Stable sort: among equally priced coffees, the first one in the receipt is free.
        var coffees = items
            .Where(item => item.Kind == ItemKind.Coffee)
            .OrderBy(item => item.PriceUah)
            .ToList();

        var stamps = stampsBefore + coffees.Count;
        var rewards = Math.Min(stamps / StampsPerReward, coffees.Count);
        var freeItems = coffees.Take(rewards).ToList();

        var discount = freeItems.Sum(item => item.PriceUah);
        var total = gross - discount;

        return new Pricing(
            total,
            discount,
            freeItems,
            BonusCalculator.PointsFor(total),
            stamps % StampsPerReward);
    }
}
