# Refunds: specification

A customer brings a drink back. `Checkout.Refund` takes one item off a receipt.

- **F1.** After a refund everything is as if the item had never been bought: the receipt is counted again
  without it, from the stamps the card had before that receipt.
- **F2.** The customer gets back the old total minus the new total. A free coffee gives back 0.
- **F3.** Stamps and points on the card change to match the new receipt.
- **F4.** The returned receipt can be used for the next refund. An item can be returned as many times as it
  was bought.
- **F5.** An item that is not on the receipt is refused with `InvalidOperationException`.
- **F6.** Only the latest receipt on the card can be refunded. An older one is refused the same way.
- **F7.** Food is not taken back, only drinks. It is refused the same way.
- A refused refund changes nothing on the card.

## Examples

| Stamps before | Receipt | Return | Money back | Stamps after | Points after |
| :- | :- | :- | :- | :- | :- |
| 0 | Latte | Latte | 75 | 0 | 0 |
| 4 | Espresso (free), Latte | Latte | 30 | 5 | 5 |
| 4 | Espresso (free), Latte | Espresso | 0 | 5 | 8 |

In the second row the espresso is no longer the sixth coffee, so the customer pays for it: 75 - 45 = 30.

## Not now

Returning several items at once, and time limits.
