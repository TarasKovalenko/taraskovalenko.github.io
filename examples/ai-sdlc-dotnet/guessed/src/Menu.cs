namespace CoffeeShop;

public enum ItemKind
{
    Coffee,
    Drink,
    Food,
}

public sealed record MenuItem(string Name, decimal PriceUah, ItemKind Kind);

public static class Menu
{
    public static readonly MenuItem Espresso = new("Espresso", 45m, ItemKind.Coffee);
    public static readonly MenuItem Latte = new("Latte", 75m, ItemKind.Coffee);
    public static readonly MenuItem Cocoa = new("Cocoa", 80m, ItemKind.Drink);
    public static readonly MenuItem Tea = new("Tea", 50m, ItemKind.Drink);
    public static readonly MenuItem Croissant = new("Croissant", 65m, ItemKind.Food);
}
