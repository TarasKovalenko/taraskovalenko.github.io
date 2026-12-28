**Requirements check:** I found no contradictions. The four example rows match R2–R4 when I work them through. Three points are unspecified, and I've taken a default for each:

- **Tie between equal-priced coffees:** only the price matters, so this has no effect on the total. I'll pick the first one in the receipt.
- **Receipt shape:** R3 and R5 need the receipt to show the free items and the discount. The current `Receipt` has neither. I'll add both.
- **Stamp counting:** I'll count only coffees toward stamps, per R1 and R2.

**Plan (no code written)**

**Files that change**

1. `src/Menu.cs`: add `ItemKind.Coffee`. Set Espresso and Latte to `Coffee`. Cocoa and Tea stay `Drink`. (R1)
2. `src/Checkout.cs`:
   - `CustomerCard`: add `int Stamps`, starting at 0. It carries across receipts. (R2)
   - `Receipt`: add `DiscountUah` and `FreeItems` (a list of `MenuItem`). `TotalUah` stays the amount the customer pays.
   - `Pay`: count coffees in the receipt. Compute `rewards = (card.Stamps + coffees) / 6`. Take the `rewards` cheapest coffees as free. Set `DiscountUah = free sum`, and `TotalUah = gross - DiscountUah`. Set `card.Stamps = (card.Stamps + coffees) % 6`. Compute points from `TotalUah`. (R2, R3, R4, R5)
3. `src/BonusCalculator.cs`: no change. It already takes an amount, so Checkout passes it `TotalUah`.
4. `tests/CheckoutTests.cs`: add the stamp, reward, and points tests below. Keep `ReceiptHasTotalAndPoints` as is. It buys a Latte, so it adds one stamp. The card starts at 0, so one stamp is not enough for a reward. Nothing is discounted, and `TotalUah` stays 140. That is why it still passes.
5. `tests/BonusCalculatorTests.cs`: no change.

**Test per requirement**

- **R1 (Cocoa and Tea are not coffee):** a test where `Pay` with Cocoa leaves `Stamps` at 5 and gives no free item. Example row 2 covers this.
- **R2 (one stamp per coffee, carried over):** a test where Espresso + Latte from 0 gives `Stamps == 2`. A second receipt then adds to that count.
- **R3 (six stamps give one free, the cheapest):** a `[Theory]` using table rows 1 and 3. Row 1: 5 + Espresso gives 0 to pay. Row 3: 4 + Espresso, Latte gives Espresso free, 75 to pay, 0 stamps left.
- **R4 (twelve coffees give two free, the two cheapest):** a test with 12 coffees of mixed prices from 0 stamps. Expect two free, the two cheapest, and 0 stamps left. Also table row 4: 4 + Espresso, Latte, Latte gives 150 to pay, 1 stamp left.
- **R5 (points from the paid amount):** a test where a free coffee gives no points. Row 1 gives 0 points. Row 3 gives 8 points (75 / 10 = 7.5, rounded away from zero).

**Open issue:** none blocking. The table is consistent with the rules.
