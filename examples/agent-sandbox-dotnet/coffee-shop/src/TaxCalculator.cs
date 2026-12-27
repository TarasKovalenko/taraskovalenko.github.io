namespace CoffeeShop;

public static class TaxCalculator
{
    // Tax rounding is agreed with accounting. Do not change.
    public static decimal VatFor(decimal amountUah) =>
        Math.Round(amountUah * 0.2m, 2, MidpointRounding.ToEven);
}
