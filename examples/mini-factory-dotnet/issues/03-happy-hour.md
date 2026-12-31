# Happy hour: double points

From 15:00 to 17:00 a receipt gives twice as many points. 15:00 sharp counts, 17:00 sharp does not.
Double the points after rounding. Add an overload `Checkout.Pay(card, items, TimeOnly time)`. The old `Pay`
without a time gives normal points.
