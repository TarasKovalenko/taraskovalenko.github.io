using CoffeeShop;

// Asks the code the questions that nobody asked the owner.
Print("Six espressos, one a day: pay for the sixth", LastOf(Repeat(Menu.Espresso, 6)).TotalUah);
Print("Points for that sixth espresso", LastOf(Repeat(Menu.Espresso, 6)).PointsEarned);
Print("Five espressos, then a cocoa: pay for the cocoa", LastOf([.. Repeat(Menu.Espresso, 5), Menu.Cocoa]).TotalUah);
Print("Five cocoas, then an espresso: pay for the espresso", LastOf([.. Repeat(Menu.Cocoa, 5), Menu.Espresso]).TotalUah);
Print("Six croissants, one a day: pay for the sixth", LastOf(Repeat(Menu.Croissant, 6)).TotalUah);
Print("Espresso and five lattes together: discount", Discount([Menu.Espresso, .. Repeat(Menu.Latte, 5)]));
Print("Five lattes and an espresso together: discount", Discount([.. Repeat(Menu.Latte, 5), Menu.Espresso]));
Print("Twelve espressos together: discount", Discount(Repeat(Menu.Espresso, 12)));

static MenuItem[] Repeat(MenuItem item, int count) => [.. Enumerable.Repeat(item, count)];

static Receipt LastOf(MenuItem[] items)
{
    var card = new CustomerCard("Olena");
    return items.Select(item => Checkout.Pay(card, [item])).ToList()[^1];
}

static decimal Discount(MenuItem[] items) =>
    items.Sum(item => item.PriceUah) - Checkout.Pay(new CustomerCard("Olena"), items).TotalUah;

static void Print(string question, decimal answer) => Console.WriteLine($"{question,-52} {answer:0}");
