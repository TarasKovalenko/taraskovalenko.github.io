using System.Reflection;
using CoffeeShop;

// Checks that the agents never see. The names match the issues.
// dotnet run --project src/Holdout -p:Shop=<shop folder> -- 03 04   (no numbers: all of them)
Check("00", "the loyalty card still works", () =>
{
    var card = Card(4);
    var receipt = Checkout.Pay(card, [Menu.Espresso, Menu.Latte, Menu.Croissant]);
    return receipt.DiscountUah == 45 && receipt.TotalUah == Menu.Latte.PriceUah + 65 && card.Stamps == 0;
});
Check("01", "latte is 80, espresso is still 45", () => Menu.Latte.PriceUah == 80 && Menu.Espresso.PriceUah == 45);
Check("02", "flat white costs 70 and gets a stamp", () =>
{
    var flatWhite = (MenuItem)typeof(Menu).GetField("FlatWhite")!.GetValue(null)!;
    var card = Card(0);
    return Checkout.Pay(card, [flatWhite]).TotalUah == 70 && flatWhite.Name == "Flat white" && card.Stamps == 1;
});
Check("03", "points double at 15:00 and 16:59, not at 14:59 or 17:00", () =>
    PointsAt(14, 59) == 5 && PointsAt(15, 0) == 10 && PointsAt(16, 59) == 10 && PointsAt(17, 0) == 5
    && Checkout.Pay(Card(0), [Menu.Espresso]).PointsEarned == 5);
Check("04", "a huge receipt gives 100 points, on the receipt and on the card", () =>
{
    var card = Card(0);
    var receipt = Checkout.Pay(card, [.. Enumerable.Repeat(Menu.Croissant, 33)]);
    return receipt.PointsEarned == 100 && card.Points == 100;
});
Check("05", "an empty receipt is refused, the card is unchanged", () =>
{
    var card = Card(3);
    try
    {
        Checkout.Pay(card, []);
        return false;
    }
    catch (ArgumentException)
    {
        return card is { Stamps: 3, Points: 0 };
    }
});
Check("08", "100 for three is 33.34, 33.33, 33.33; nobody is an error", () =>
    Split(100m, 3).SequenceEqual([33.34m, 33.33m, 33.33m]) && Split(0.05m, 3).SequenceEqual([0.02m, 0.02m, 0.01m])
    && Split(75m, 1).SequenceEqual([75m]) && Throws<ArgumentOutOfRangeException>(() => Split(75m, 0)));
Check("03+04", "100 points is the limit in the happy hour too", () =>
    PayAt(Card(0), [.. Enumerable.Repeat(Menu.Croissant, 12)], new(16, 0)).PointsEarned == 100);

static CustomerCard Card(int stamps) => new("Olena") { Stamps = stamps };

static decimal PointsAt(int hour, int minute) => PayAt(Card(0), [Menu.Espresso], new(hour, minute)).PointsEarned;

static Receipt PayAt(CustomerCard card, MenuItem[] items, TimeOnly time) =>
    (Receipt)Call("Pay", [typeof(CustomerCard), typeof(IReadOnlyList<MenuItem>), typeof(TimeOnly)], card, items, time);

static IEnumerable<decimal> Split(decimal total, int people) =>
    (IEnumerable<decimal>)Call("Split", [typeof(decimal), typeof(int)], total, people);

// New methods are called by name, so the checks also compile for a shop that does not have them yet.
static object Call(string method, Type[] types, params object[] arguments)
{
    try
    {
        return typeof(Checkout).GetMethod(method, types)!.Invoke(null, arguments)!;
    }
    catch (TargetInvocationException e)
    {
        throw e.InnerException!;
    }
}

static bool Throws<T>(Action action) where T : Exception
{
    try
    {
        action();
        return false;
    }
    catch (T)
    {
        return true;
    }
}

void Check(string id, string rule, Func<bool> holds)
{
    if (args.Length > 0 && !args.Contains(id))
    {
        return;
    }

    string verdict;
    try
    {
        verdict = holds() ? "ok" : "WRONG";
    }
    catch (Exception e)
    {
        verdict = $"WRONG ({e.GetType().Name})";
    }

    Console.WriteLine($"{id,-6} {rule,-62} {verdict}");
}
