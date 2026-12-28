---
title: "Is Cocoa a Coffee? The AI SDLC on One Small Feature"
description: "One feature from the owner's request to a customer complaint: what an AI agent does at each stage, what stays with people, and how a mistake gets past green tests and review."
author: Taras Kovalenko
date: 2026-12-28 10:56:00 +0200
categories: [AI, .net, C#]
tags: [AI, LLM, AI Agents, AI SDLC, Requirements, Code Review, Claude Code]
mermaid: true
lang: en
locale: en_US
translation_key: ai-sdlc
translation_status: reviewed
permalink: "/en/posts/ai-sdlc/"
---

The owner of the coffee shop brought a napkin. It says: "Loyalty card. Five coffees, the sixth one is free."

Looks clear enough. But is cocoa a coffee? If someone buys an espresso and a latte, which one is the sixth? And does the free one earn points?

An agent will write this code before you finish the article. Let's take the napkin through every stage, right up to a customer complaint, and see what's left for us to do.

## What the AI SDLC is

The SDLC is the usual path of a program: requirements, plan, code, tests, review, support. The AI SDLC is the same path, except an agent works at every stage too. I didn't find a single standard behind the name, but there are specific methodologies, such as [AI-DLC from AWS](https://aws.amazon.com/blogs/devops/ai-driven-development-life-cycle/){:target="_blank" rel="noopener"}. That's a separate conversation.

Ours is a simple version. Each stage leaves a file behind, and the next stage starts from it:

```mermaid
flowchart LR
    A["Napkin"] --> B["Requirements"]
    B --> C["Plan"]
    C --> D["Code and tests"]
    D --> E["Review"]
    E --> F["Support"]
    F -.->|"new rule"| B
```

Why files? I ran each stage in a new session, and a new session doesn't remember what was agreed in the last one. Neither do colleagues, by the way.

Claude Haiku 5.5 did all the work through `claude -p`.

## First, without any stages

For comparison I just asked: "The owner asks for a loyalty card: five coffees, the sixth one is free. Add it to the checkout and cover it with tests." Six times, each on a fresh copy.

Six times I got working code with green tests, mostly in under a minute. And six times the same decisions: espresso and latte are coffee, cocoa and tea aren't, and the free one is whichever comes sixth in the receipt.

The agent wasn't being sneaky: every report said what it counted as coffee. The assumptions are sensible, I'd have made them too. It's just that nobody asked the owner.

And the owner wanted something else. Here's what happens when the card has four stamps and the customer buys an espresso for 45 and a latte for 75:

| | Free | To pay |
| :- | :- | :-: |
| The agent decided | the latte, it's the sixth | 45 |
| The owner wanted | the espresso, it's cheaper | 75 |

That's a 30 UAH difference, and the tests won't show it, because they were written for the same assumption.

## Requirements: let the agent ask

Now in order. The same request, but instead of code I asked for a list of questions for the owner, each with what would go wrong if we guessed.

Five runs, about fifteen seconds each. All five asked what counts as coffee. All five asked which cup is free. One of the questions went like this:

> Which cup is free: the sixth one bought, or the cheapest of the six?

So the agent does see the holes in the requirements. When you ask for code, it just patches them itself and mentions it afterwards in the report.

Not every question is equally useful. One run worried the owner might be surprised that a croissant doesn't count as coffee. The owner will probably cope.

I played the owner. I wrote the answers down in `2-requirements.md`, each with a number:

```markdown
- **R1.** Espresso and Latte are coffee. Cocoa and Tea are not, whatever the baristas say.
- **R3.** Each time the card reaches six stamps, one coffee in that receipt is free and the six stamps are
  gone. The free one is the cheapest coffee in the receipt, not the last one added.
- **R5.** Bonus points are counted from what the customer paid, so a free coffee gives no points.
```

Below them is a table with four examples: how many stamps there were, what was bought, how much to pay. We'll need it later.

## The plan: the cheapest place for a mistake

Next the agent read the requirements and wrote a plan: which files to change and which test covers each rule. Twenty-five seconds, one screen of text. It looked solid if you didn't read closely. I left it alone and sent it straight to implementation to see what would happen.

What happened was 13 tests, all green. Then I ran a program that knows nothing about the plan. It just buys six espressos and looks at how much it's asked to pay:

```text
Six espressos, one a day: pay for the sixth          45
```

The sixth costs the same as the fifth. The mistake was in the plan: `TotalUah`, the amount to pay, stayed the sum without the discount, and a new `PaidUah` field appeared next to it. The discount is calculated and sits in the receipt. A till that reads `TotalUah` just never hears about it.

Could the agent have known that the till reads that field? The code doesn't say so outright, but it could be guessed: all six "just do it" runs kept the amount to pay in `TotalUah`. This time it decided otherwise and even mentioned it in the report, one line among many. I knew what was needed, and I hadn't told it. Spots like this are why the plan is worth reading while there's no code yet.

And the review? I gave this change to four new sessions along with the requirements. Four answers out of four: `READY`. They checked every rule, worked the examples out by hand, and it all added up, because `PaidUah` really is correct.

The mistake went from the plan into the code and the tests, and the review compared those with the requirements, which say nothing about the field name. The only thing that called it a mistake was the program that buys coffee and looks at `TotalUah`. I'd written it before there was a plan.

Fixing the plan took a few sentences from me and thirteen seconds of the agent's work. Two smaller slips went out along with it.

## Code and tests: the dullest stage

With the corrected plan the agent finished in 45 seconds. Now there are twelve tests, eight of them new, with requirement numbers in the names:

```cs
[Fact]
public void R1_CocoaIsNotCoffee()
{
    var card = new CustomerCard("Olena") { Stamps = 5 };

    var receipt = Checkout.Pay(card, [Menu.Cocoa]);

    Assert.Equal(5, card.Stamps);
    Assert.Empty(receipt.FreeItems);
    Assert.Equal(80m, receipt.TotalUah);
}
```

The number in the name looks like a small thing, but we'll need it.

The outside check is happy too: the sixth coffee costs zero, and out of an espresso and five lattes the free one is the espresso.

## Review: compared to what

A review needs something to compare with. I took five of the "just do it" versions from the start of the article, where the wrong coffee is free, and sent each one to review twice. Once with the quote from the napkin, once with the requirements file.

| The review knows | `NEEDS WORK` verdicts | What it says about the free coffee |
| :- | :-: | :- |
| Only the napkin | 3 of 5 | depends on the order in the receipt, worth asking |
| The requirements | 5 of 5 | breaks R3: should be 75, the code charges 45 |

The napkin review isn't bad either. Three times it noticed the suspicious spot, but it couldn't prove anything. Twice more it answered `READY`, and by the napkin it was right: the sixth coffee is free, what else do you want.

With the requirements it named a specific rule every time, and an example from the table that didn't add up. It doesn't catch everything, though. If something isn't in the document, the review may well stay quiet, as it did with `TotalUah`.

## Support: a letter from a customer

The feature works, and a letter arrives:

> I had four stamps on my card. I bought an espresso and a latte, and you gave me the espresso for free. But the sixth coffee was the latte!

I told the agent: if it's a bug, fix it; if it isn't, change nothing and write a reply to the customer. Four runs out of four pointed to R3 and left the code alone, and two also pointed to the row in the table. Each took under ten seconds.

I also ran the same thing four times without the documents folder. The agent left the code alone here too, and all four answers were right: it read the rule in the code and in the tests, one of which is even called `R3_SixthStampGivesCheapestCoffeeFree`. But now the agent could only say that the code works this way. The code doesn't show whether the owner meant it, and one run suggested checking.

Do read the letters before you send them, though. In one the agent told the customer that the stamps were "carried forward as usual". There are zero of them.

## Where the queue went

All of it together:

| Stage | Agent | Agent's time | Person | What stays |
| :- | :- | :-: | :- | :- |
| Requirements | asks questions | 15 s | answers them | `2-requirements.md` |
| Plan | writes, then corrects | 25 s + 13 s | looks for what the agent doesn't know | `3-plan.md` |
| Code and tests | writes and runs | 45 s | runs the outside check | code, numbered tests |
| Review | compares with the requirements | 20-30 s | decides whether to merge | `4-review.md` |
| Support | finds the rule, writes a reply | 8 s | reads the letter, changes the rules | `5-support.md` |

The agent's time is about two minutes for everything. I didn't measure the human time: I played the owner myself and answered at once. Yours will get back to you on Thursday.

So the waiting happens in the "Person" column. Other teams see something similar. Faros AI [analyzed data from over ten thousand developers](https://www.faros.ai/blog/ai-software-engineering){:target="_blank" rel="noopener"}: in the quarters when teams used AI most, they merged 98% more pull requests than when they used it least, and review time was 91% longer. Data like this doesn't prove AI is to blame, and the company does sell engineering analytics. But the picture is familiar.

The 2025 DORA report [calls AI an amplifier](https://dora.dev/dora-report-2025/){:target="_blank" rel="noopener"}: it magnifies an organization's strengths and its weaknesses. If your requirements live on napkins, you now implement napkins much faster.

## What to take from this

You don't need five documents for every button. To fix a typo, just fix the typo. But for a feature with money in it, or with the word "obviously", I'd do this:

1. Ask for questions first, not for code. That's fifteen seconds.
2. Write the answers down with numbers, plus a few worked examples.
3. Read the plan yourself and look for what the agent couldn't have known.
4. Run the review in a new session and give it the requirements.
5. Have at least one check that wasn't written from the plan. Ours buys six espressos.

The experiment is small: one feature, one model, forty runs for about 29 cents. Don't derive percentages from it, but do try it on a task of your own.

## Conclusion

The agent wrote the code for this feature in 45 seconds. But whether cocoa is a coffee, and which cup to give away, isn't something the code can tell you. The agent can ask, and it can even answer for itself. Still, the 30 UAH come out of the owner's till, so let the owner decide.

And keep the napkin. It's the only document the owner wrote.

All four versions of the shop, the documents and the check are in the [repository](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/ai-sdlc-dotnet){:target="_blank" rel="noopener"}:

```bash
git clone https://github.com/TarasKovalenko/taraskovalenko.github.io.git
cd taraskovalenko.github.io/examples/ai-sdlc-dotnet

dotnet run --project src/Decisions -p:Shop=wrong-plan
dotnet run --project src/Decisions -p:Shop=finished
```

## Sources and further reading

- [AWS: AI-Driven Development Life Cycle](https://aws.amazon.com/blogs/devops/ai-driven-development-life-cycle/){:target="_blank" rel="noopener"}
- [DORA: State of AI-assisted Software Development 2025](https://dora.dev/dora-report-2025/){:target="_blank" rel="noopener"}
- [Faros AI: The AI Productivity Paradox](https://www.faros.ai/blog/ai-software-engineering){:target="_blank" rel="noopener"}
- [Claude Code: how to ask the agent to interview you](https://code.claude.com/docs/en/best-practices){:target="_blank" rel="noopener"}
- [Working example: the coffee shop in four states](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/ai-sdlc-dotnet){:target="_blank" rel="noopener"}
- [A Box Labeled Misc: skills for an AI agent](/en/posts/agent-skills/){:target="_blank" rel="noopener"}
- [Sand in the Pockets: a sandbox for an AI agent](/en/posts/agent-sandbox/){:target="_blank" rel="noopener"}
