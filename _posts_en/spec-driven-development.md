---
title: "Give Me Back My Latte: Chat vs. a Specification"
description: "One feature built two ways: in a conversation with an AI agent and from a specification. We count corrections, time and money, and then find a hole in the specification itself."
author: Taras Kovalenko
date: 2026-12-28 19:47:00 +0200
categories: [AI, .net, C#]
tags: [AI, LLM, AI Agents, Spec-Driven Development, Requirements, Claude Code]
mermaid: true
lang: en
locale: en_US
translation_key: spec-driven-development
translation_status: reviewed
permalink: "/en/posts/spec-driven-development/"
---

A customer returns a latte that cost 75 UAH. How much do you give back?

If you said "75", somebody has just stolen an espresso from you. The card had four stamps, the customer bought an espresso and a latte, and the espresso was free as the sixth coffee. Now they return the latte. That makes five coffees, nothing is free any more, and the espresso has already been drunk. You owe them 30.

In the requirements for the example from the [article about the AI SDLC](/en/posts/ai-sdlc/){:target="_blank" rel="noopener"} refunds stayed in the "not now" section. Now it is. And we'll build them twice: in a chat, the usual way, and from a specification.

## What spec-driven development is

It's when you write and agree on a specification first, and the agent implements that:

```mermaid
flowchart LR
    A["Request"] --> B["Specification"]
    B --> C["Plan<br/>and tasks"]
    C --> D["Code"]
    D --> E["Check"]
    B -.->|"what to compare with"| E
```

How long the specification lives depends on the team. Birgitta Böckeler from Thoughtworks [describes three levels](https://www.martinfowler.com/articles/exploring-gen-ai/sdd-3-tools.html){:target="_blank" rel="noopener"}:

- **spec-first**: you write it, implement it, and from then on only the code lives;
- **spec-anchored**: the specification is kept and edited together with the code;
- **spec-as-source**: a person edits only the specification, and the code is generated from it.

I tried the second one. I didn't ask for a separate plan file, the feature is too small.

## The setup

Before the first run I wrote a check with six cases: what the owner expects. The agent didn't see it. Then five runs each way with Claude Haiku 5.5, every time from a fresh copy.

**Chat.** I ask: "Customers want to return drinks. Implement `Checkout.Refund`: it takes one item off a receipt and gives the money back. Cover it with tests and run them". Then I look at the check and write what's wrong in the same conversation. All of it at once, with numbers. In real life these mistakes would arrive one at a time, from the cashier.

**Specification.** First I ask the agent for its questions. The `spec.md` itself I had written beforehand, the same one for all five runs, and a new session implements it.

The unfair part up front: I wrote both the check and the specification. Of course they match. So this isn't about which way is smarter. The agent gets the same answers in both cases, the question is when.

## Chat: everything is green, everything is wrong

Five runs, five cheerful reports that all the tests pass. My check, meanwhile:

```text
latte   Return the only latte: all the money, stamp and points go back       ok
paid    4 stamps, espresso (free) + latte, return the latte: 30 back         WRONG (InvalidOperationException)
free    4 stamps, espresso (free) + latte, return the espresso: 0 back       WRONG (InvalidOperationException)
both    Return both, one after another: 75 back, the card is as before       WRONG (InvalidOperationException)
absent  Return a tea that was not bought: refused, the card is unchanged     ok
old     Return from an older receipt: refused, the card is unchanged         WRONG
```

This is a separate, sixth run, and its code is in the example. The five main ones were similar: four mistakes out of six in four of the runs, and two in one.

My favorite is the run that decided only drinks can be returned, meaning anything marked `Drink`. Coffee on our menu is marked `Coffee`. So in this coffee shop you can return a cocoa or a tea, but not a coffee. To its credit, it said so in the report.

One run, though, worked out the 30 UAH on its own. The agent isn't stupid, nobody had told it the rules.

After my list of mistakes four runs got it right the first time, and the fifth on the second try.

## Specification: I had to think first

The agent's questions were to the point. In four runs of five they included this one: does coffee count as a drink when it comes to refunds. The same thing one of the chats tripped over, only before there was any code.

Separate rules get tangled quickly here: take the stamp off, and if the coffee was the sixth then undo the discount, and if a different one was free... Instead, almost everything fits into one rule, F1:

```markdown
- **F1.** After a refund everything is as if the item had never been bought: the receipt is counted again
  without it, from the stamps the card had before that receipt.
- **F2.** The customer gets back the old total minus the new total. A free coffee gives back 0.
- **F6.** Only the latest receipt on the card can be refunded. An older one is refused the same way.
```

"As if it had never been bought". Most of the other rules follow from that, and the code does just that: it counts the receipt again.

A new session, a request to implement `docs/spec.md` and put the rule number in each test name. The check is green. Five times out of five, without a single correction.

## The bill

Then the owner changed her mind: food isn't taken back. In the chat I added that as the next message. In the specification I added a line, F7, and asked a new session to bring the code in line. Both ways got it right the first time in every run. In two of the chats, though, the code already refused food.

Averages over five runs:

| | Chat | Specification |
| :- | :-: | :-: |
| Passed the check right away | 0 of 5 | 5 of 5 |
| My messages with corrections | 1-2 | 0 |
| Agent's time in total | 136 s | 102 s |
| Total cost | 3.2 cents | 2.6 cents |
| Of that, the rule change | 14 s, 0.4 cents | 19 s, 0.7 cents |

In money the difference is laughable, and the change was even cheaper in the chat. Probably because a new session had to read everything again. If I'd counted only tokens, there'd be no article.

What interests me more is when I found out about the mistakes. In the chat I first got a convincing report with green tests, and without an outside check I'd have gone for a coffee. The specification I had to write myself, and that time isn't in the table, because I didn't measure it. In return, the "as if it had never been bought" rule existed before the code and not after a complaint.

And it stayed. The chat will be closed, and in half a year somebody will ask why we gave back 30 for a latte.

## And now the hole in my specification

Proud of myself, I reread the reports. In one of the five the agent wrote that F2 contradicts itself. I checked, and it does.

The card has five stamps, and the receipt has an espresso and two lattes. The espresso is the sixth coffee, it's free, 150 is paid. The customer returns the espresso:

- By the first half of F2 we count again: two lattes are left, and the first of them is now the sixth and free. The new total is 75, so 75 goes back.
- By the second half, "a free coffee gives back 0".

One run chose zero and asked me to confirm. The other four silently give back 75. All five passed the check, because this case wasn't there either: it was one hole in one head, and it got into both files the same way.

The code from the chat gives back 75 here too, all five times. But two of the five chats mentioned it in the report and asked me to confirm. Two against one, and not in the specification's favor.

So a bad rule in a specification is still a bad rule. You can just see it, and spot a contradiction with your own eyes while it's still text. Adding "if the rules contradict each other, say so first" to the request wouldn't hurt either. I hadn't.

## When a specification is too much

For comparison I gave it the task "a latte now costs 80". Three times directly, and three times with the full ceremony: specification, plan, implementation, each in a new session.

| | Directly | With ceremony |
| :- | :-: | :-: |
| Agent's time | 21 s | 64 s |
| Cost | 0.7 cents | 2 cents |
| Documents | 0 | 118-155 lines |

The code is right in all six cases. So that's more than a hundred lines of prose to turn 75 into 80. The documents are tidy, they even have a section on behavioral impact.

Böckeler saw the same in a real tool: Kiro turned [a small bug into 4 user stories with 16 acceptance criteria](https://www.martinfowler.com/articles/exploring-gen-ai/sdd-3-tools.html){:target="_blank" rel="noopener"}. She compared it to using a sledgehammer to crack a nut.

I've drawn the line for myself like this. If I can say in one sentence how to check the result, I write it in the chat. If I start a sentence with "but what if", I sit down to write a specification.

## How to write one the agent understands

I'd take four things from this experiment:

1. Look for one rule that the others follow from. If you have more exceptions than rules, you don't understand the task yet.
2. Add a table of examples with numbers. In three runs of five the agent turned it into tests almost word for word.
3. Number the rules and ask for the number in the test name.
4. Write down what you're not doing. Otherwise you'll get it as a present.

There are ready-made tools for the process: GitHub's Spec Kit, OpenSpec, Kiro. I made do with one Markdown file on purpose, to show that the idea itself is what works.

## Conclusion

The agent doesn't care where a rule comes from, a chat or a file. You do. In a chat you find out about it when you find the mistake, with a specification you find out while writing it.

As for the latte, I wouldn't return it at all. I'd finish it.

The four shops, the specification with the hole and the check are in the [repository](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/spec-driven-dotnet){:target="_blank" rel="noopener"}:

```bash
git clone https://github.com/TarasKovalenko/taraskovalenko.github.io.git
cd taraskovalenko.github.io/examples/spec-driven-dotnet

dotnet run --project src/Acceptance -p:Shop=chat-first-try
dotnet run --project src/Acceptance -p:Shop=spec -- --food-stays
```

## Sources and further reading

- [Birgitta Böckeler: Understanding Spec-Driven Development](https://www.martinfowler.com/articles/exploring-gen-ai/sdd-3-tools.html){:target="_blank" rel="noopener"}
- [GitHub Spec Kit](https://github.com/github/spec-kit){:target="_blank" rel="noopener"}
- [OpenSpec](https://github.com/Fission-AI/OpenSpec){:target="_blank" rel="noopener"}
- [Working example: refunds in a coffee shop](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/spec-driven-dotnet){:target="_blank" rel="noopener"}
- [Is Cocoa a Coffee? The AI SDLC on one feature](/en/posts/ai-sdlc/){:target="_blank" rel="noopener"}
