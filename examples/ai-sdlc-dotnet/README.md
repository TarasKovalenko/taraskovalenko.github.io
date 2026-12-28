# One small feature through the whole AI SDLC (.NET 10)

A runnable companion project for the article **Is Cocoa a Coffee? The AI SDLC on One Small Feature**.

The owner of a coffee shop asks: "Five coffees, the sixth one is free." The folders are the same shop at
four moments:

- [`start`](start) before the feature
- [`guessed`](guessed) after "just add it": the agent chose the rules itself
- [`wrong-plan`](wrong-plan) built from the requirements and a plan with a mistake in it
- [`finished`](finished) built from the corrected plan, with every document in [`finished/docs`](finished/docs)

The requirements are written by hand. The feature code with its tests, the plans, the review and the support
answer were written by Claude Haiku 5.5 and are kept as they came out, with a heading added to the last two.

## Ask the shop

[`src/Decisions`](src/Decisions) asks the code what it does with cocoa, mixed receipts and points:

```bash
dotnet run --project src/Decisions -p:Shop=guessed
dotnet run --project src/Decisions -p:Shop=wrong-plan
dotnet run --project src/Decisions -p:Shop=finished
```

In `wrong-plan` the sixth espresso still costs 45, although all of its tests pass.

## Tests

```bash
dotnet test finished
```

It works for the other folders too.
