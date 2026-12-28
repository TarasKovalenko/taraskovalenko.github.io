# Refunds in a coffee shop: chat vs. a specification (.NET 10)

A runnable companion project for the article **Give Me Back My Latte: Chat vs. a Specification**.

- [`start`](start) the shop before refunds, with an empty `Checkout.Refund`
- [`chat-first-try`](chat-first-try) after one message in a chat
- [`chat`](chat) another run: after the corrections and the later "no food" rule in the same chat
- [`spec`](spec) built from [`spec/docs/spec.md`](spec/docs/spec.md)
- [`src/Acceptance`](src/Acceptance) what the owner expects, written before the agent saw the task

The shops were written by Claude Haiku 5.5 and are kept as they came out. The specification and the
acceptance check are written by hand.

```bash
dotnet run --project src/Acceptance -p:Shop=chat-first-try
dotnet run --project src/Acceptance -p:Shop=chat -- --food-stays
dotnet run --project src/Acceptance -p:Shop=spec -- --food-stays
dotnet test chat-first-try
```

`chat-first-try` passes all of its own tests and fails four of the six checks.

The specification still has a hole, left in on purpose: with five stamps, return the free espresso from "espresso and
two lattes". F1 and the second half of F2 give different answers.
