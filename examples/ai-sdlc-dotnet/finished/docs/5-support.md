# A complaint

> I had four stamps on my card. I bought an espresso and a latte, and you gave me the espresso for free.
> But the sixth coffee was the latte!

The agent answered:

No bug, so I changed nothing. The code follows the agreed requirements.

The customer's receipt is the case in `docs/2-requirements.md` (R3 and the example table): with 4 stamps, buying Espresso and Latte gives the Espresso free, 75 to pay, 0 stamps left. `src/Checkout.cs` sorts the receipt's coffees by price and makes the cheapest ones free, so the Espresso (45) is free and the Latte (75) is paid. The test `R3_SixthStampGivesCheapestCoffeeFree` covers this row.

The customer's "the sixth coffee was the latte" is not how the rule works. The reward goes to the cheapest coffee on the receipt, not the one that reached the sixth stamp. The original request said "the sixth one is free," which is ambiguous, but the requirements doc records the cheapest-coffee rule.

Reply to the customer:

> Hi, thanks for writing. You're right that your sixth stamp came with the latte, but our loyalty rule gives the free drink to the cheapest coffee on the receipt, not the last one you added. On your receipt that was the espresso, so it was free and you paid for the latte. Your card is now back to zero stamps. If you have questions about how the card works, just ask us and we'll explain. Thanks for being a regular customer!

Not run: I didn't run the test suite. This check was by reading the code and the requirements, and the tests match them.
