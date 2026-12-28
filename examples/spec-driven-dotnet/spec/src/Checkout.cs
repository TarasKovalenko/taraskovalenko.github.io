namespace CoffeeShop;

public sealed class CustomerCard(string owner)
{
    public string Owner { get; } = owner;

    public decimal Points { get; set; }

    public int Stamps { get; set; }

    /// <summary>The latest receipt on the card, with the stamps and points the card had before it.</summary>
    internal LastSale? Last { get; set; }
}

internal sealed record LastSale(Receipt Receipt, int StampsBefore, decimal PointsBefore);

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
        var stampsBefore = card.Stamps;
        var pointsBefore = card.Points;

        var (receipt, stampsAfter) = Count(stampsBefore, items);

        card.Stamps = stampsAfter;
        card.Points = pointsBefore + receipt.PointsEarned;
        card.Last = new LastSale(receipt, stampsBefore, pointsBefore);

        return receipt;
    }

    /// <summary>Takes one item back. Returns the money for the customer and the receipt without the item.</summary>
    /// <exception cref="InvalidOperationException">The item cannot be returned.</exception>
    public static RefundResult Refund(CustomerCard card, Receipt receipt, MenuItem item)
    {
        var last = card.Last;
        if (last is null || !ReferenceEquals(last.Receipt, receipt))
        {
            throw new InvalidOperationException("Only the latest receipt on the card can be refunded.");
        }

        if (item.Kind == ItemKind.Food)
        {
            throw new InvalidOperationException($"{item.Name} is food and cannot be refunded.");
        }

        if (!receipt.Items.Contains(item))
        {
            throw new InvalidOperationException($"{item.Name} is not on this receipt.");
        }

        var remaining = receipt.Items.ToList();
        remaining.Remove(item);

        // Count the receipt again as if the item had never been bought.
        var (newReceipt, stampsAfter) = Count(last.StampsBefore, remaining);

        // A free coffee gives back nothing. If a paid copy of the same item is on the receipt, the returned copy was paid for.
        var paidCopies = receipt.Items.Count(i => i == item) - receipt.FreeItems.Count(i => i == item);
        var returnsFreeItem = receipt.FreeItems.Contains(item) && paidCopies == 0;
        var moneyBack = returnsFreeItem ? 0m : receipt.TotalUah - newReceipt.TotalUah;

        card.Stamps = stampsAfter;
        card.Points = last.PointsBefore + newReceipt.PointsEarned;
        card.Last = last with { Receipt = newReceipt };

        return new RefundResult(moneyBack, newReceipt);
    }

    private static (Receipt Receipt, int StampsAfter) Count(int stampsBefore, IReadOnlyList<MenuItem> items)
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
        var points = BonusCalculator.PointsFor(total);

        var receipt = new Receipt(total, points, discount, freeItems, items.ToList());
        return (receipt, stamps % StampsPerReward);
    }
}
