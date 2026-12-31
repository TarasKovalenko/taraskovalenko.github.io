# Refuse an empty receipt

`Checkout.Pay` with no items should throw `ArgumentException` and leave the card alone. Now it returns a
receipt for zero.
