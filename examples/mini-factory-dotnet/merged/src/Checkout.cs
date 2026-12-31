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

public static class Checkout
{
    public const int StampsPerReward = 6;

    private static readonly TimeOnly HappyHourStart = new(15, 0);
    private static readonly TimeOnly HappyHourEnd = new(17, 0);

    public static Receipt Pay(CustomerCard card, IReadOnlyList<MenuItem> items)
    {
        return PayWithMultiplier(card, items, pointsMultiplier: 1);
    }

    public static Receipt Pay(CustomerCard card, IReadOnlyList<MenuItem> items, TimeOnly time)
    {
        // Happy hour: 15:00 inclusive, 17:00 exclusive.
        var inHappyHour = time >= HappyHourStart && time < HappyHourEnd;
        return PayWithMultiplier(card, items, pointsMultiplier: inHappyHour ? 2 : 1);
    }

    private static Receipt PayWithMultiplier(CustomerCard card, IReadOnlyList<MenuItem> items, int pointsMultiplier)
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
        // Multiplier is applied after rounding, so 75 paid gives 8 normally and 16 in happy hour.
        var points = BonusCalculator.PointsFor(total) * pointsMultiplier;

        card.Stamps = stamps % StampsPerReward;
        card.Points += points;

        return new Receipt(total, points, discount, freeItems);
    }
}
