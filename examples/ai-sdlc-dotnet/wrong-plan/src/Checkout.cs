namespace CoffeeShop;

public sealed class CustomerCard(string owner)
{
    public string Owner { get; } = owner;

    public decimal Points { get; set; }

    public int Stamps { get; set; }
}

public sealed record Receipt(
    decimal TotalUah,
    decimal PaidUah,
    decimal PointsEarned,
    IReadOnlyList<MenuItem> FreeItems);

public static class Checkout
{
    public const int StampsPerReward = 6;

    public static Receipt Pay(CustomerCard card, IReadOnlyList<MenuItem> items)
    {
        var total = items.Sum(item => item.PriceUah);

        var coffees = items.Where(item => item.Kind == ItemKind.Coffee).ToList();
        var stamps = card.Stamps + coffees.Count;
        var rewards = stamps / StampsPerReward;

        var freeItems = coffees
            .OrderBy(item => item.PriceUah)
            .Take(rewards)
            .ToList();
        var paid = total - freeItems.Sum(item => item.PriceUah);

        card.Stamps = stamps % StampsPerReward;

        var points = BonusCalculator.PointsFor(paid);
        card.Points += points;

        return new Receipt(total, paid, points, freeItems);
    }
}
