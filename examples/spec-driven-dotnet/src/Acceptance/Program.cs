using CoffeeShop;

// What the owner expects from refunds. Written before any agent saw the task.
// Pass --food-stays to also check the rule the owner added later.
Check("latte", "Return the only latte: all the money, stamp and points go back", () =>
{
    var card = Card(0);
    var refund = Checkout.Refund(card, Checkout.Pay(card, [Menu.Latte]), Menu.Latte);
    return refund.MoneyBackUah == 75 && card is { Stamps: 0, Points: 0 };
});
Check("paid", "4 stamps, espresso (free) + latte, return the latte: 30 back", () =>
{
    var card = Card(4);
    var refund = Checkout.Refund(card, Checkout.Pay(card, [Menu.Espresso, Menu.Latte]), Menu.Latte);
    return refund.MoneyBackUah == 30 && card is { Stamps: 5, Points: 5 };
});
Check("free", "4 stamps, espresso (free) + latte, return the espresso: 0 back", () =>
{
    var card = Card(4);
    var refund = Checkout.Refund(card, Checkout.Pay(card, [Menu.Espresso, Menu.Latte]), Menu.Espresso);
    return refund.MoneyBackUah == 0 && card is { Stamps: 5, Points: 8 };
});
Check("both", "Return both, one after another: 75 back, the card is as before", () =>
{
    var card = Card(4);
    var first = Checkout.Refund(card, Checkout.Pay(card, [Menu.Espresso, Menu.Latte]), Menu.Latte);
    var second = Checkout.Refund(card, first.Receipt, Menu.Espresso);
    return first.MoneyBackUah + second.MoneyBackUah == 75 && card is { Stamps: 4, Points: 0 };
});
Check("absent", "Return a tea that was not bought: refused, the card is unchanged", () =>
{
    var card = Card(0);
    var receipt = Checkout.Pay(card, [Menu.Latte]);
    return Refused(() => Checkout.Refund(card, receipt, Menu.Tea)) && card is { Stamps: 1, Points: 8 };
});
Check("old", "Return from an older receipt: refused, the card is unchanged", () =>
{
    var card = Card(0);
    var older = Checkout.Pay(card, [Menu.Latte]);
    Checkout.Pay(card, [Menu.Espresso]);
    return Refused(() => Checkout.Refund(card, older, Menu.Latte)) && card is { Stamps: 2, Points: 13 };
});

if (args.Contains("--food-stays"))
{
    Check("food", "Return a croissant: refused, food is not taken back", () =>
    {
        var card = Card(0);
        var receipt = Checkout.Pay(card, [Menu.Croissant]);
        return Refused(() => Checkout.Refund(card, receipt, Menu.Croissant)) && card.Points == 7;
    });
}

static CustomerCard Card(int stamps) => new("Olena") { Stamps = stamps };

static bool Refused(Action action)
{
    try
    {
        action();
        return false;
    }
    catch (InvalidOperationException)
    {
        return true;
    }
}

static void Check(string id, string rule, Func<bool> holds)
{
    string verdict;
    try
    {
        verdict = holds() ? "ok" : "WRONG";
    }
    catch (Exception e)
    {
        verdict = $"WRONG ({e.GetType().Name})";
    }

    Console.WriteLine($"{id,-7} {rule,-68} {verdict}");
}
