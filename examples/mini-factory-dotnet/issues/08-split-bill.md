# Split the bill

`Checkout.Split(decimal totalUah, int people)` returns what each person pays, as a list. Shares are in whole
kopiykas and add up to the total exactly. If it does not divide evenly, the first people in the list pay one
kopiyka more. Fewer than one person is an `ArgumentOutOfRangeException`.
