# Loyalty card: requirements

The agent asked, the owner answered.

- **R1.** Espresso and Latte are coffee. Cocoa and Tea are not, whatever the baristas say.
- **R2.** Every coffee puts one stamp on the card. Stamps carry over between receipts.
- **R3.** Each time the card reaches six stamps, one coffee in that receipt is free and the six stamps are
  gone. The free one is the cheapest coffee in the receipt, not the last one added.
- **R4.** Twelve coffees in one receipt give two free ones, the two cheapest.
- **R5.** Bonus points are counted from what the customer paid, so a free coffee gives no points.
- **R6.** Happy hour: from 15:00 (inclusive) to 17:00 (exclusive), a receipt gives double points. The points
  are doubled after rounding. Stamps and free coffee are unchanged, and a free coffee still gives no points per R5.
- **R6.** A receipt earns at most 100 points. Points are counted after the free-coffee discount, then capped.

## Examples

| Stamps before | Receipt | Free | To pay | Stamps after |
| :- | :- | :- | :- | :- |
| 5 | Espresso | Espresso | 0 | 0 |
| 5 | Cocoa | nothing | 80 | 5 |
| 4 | Espresso, Latte | Espresso | 75 | 0 |
| 4 | Espresso, Latte, Latte | Espresso | 150 | 1 |
| 0 | Latte at 15:30 (happy hour, 16 points) | nothing | 75 | 1 |
| 0 | Office order, 2,140 UAH paid: 100 points, not 214 | nothing | 2,140 | – |

## Not now

Refunds, expiry dates, and choosing which coffee is free.
