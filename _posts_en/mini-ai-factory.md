---
title: "The Barista Wants Cocoa: Building a Small Agent Factory in C#"
description: "Eight tasks, separate worktrees, tests, a review by another agent and a person at the end. We count how many made it, and see how the factory itself pushed an agent into breaking a rule."
author: Taras Kovalenko
date: 2026-12-31 13:29:00 +0200
categories: [AI, .net, C#]
tags: [AI, LLM, AI Agents, AI Factory, Harness, Claude Code, Git]
mermaid: true
lang: en
locale: en_US
translation_key: mini-ai-factory
translation_status: reviewed
permalink: "/en/posts/mini-ai-factory/"
---

The coffee shop has eight tasks in its tracker. The latte got more expensive. A flat white needs adding. Somebody asks to "make the discounts better". And a barista suggests giving a stamp for cocoa, although the owner [has already said](/en/posts/ai-sdlc/){:target="_blank" rel="noopener"} that cocoa isn't coffee.

In the [previous article](/en/posts/ai-factory/){:target="_blank" rel="noopener"} we worked out what a code factory is. Now let's build a small one of our own and see what it finishes and where it breaks. Spoiler: it broke because of me.

## What moves along the belt

```mermaid
flowchart LR
    A["Issue"] --> B{"Triage<br/>and plan"}
    B -->|"a question"| Q["Person"]
    B -->|"clear"| C["Code in its<br/>own worktree"]
    C --> D{"Tests"}
    D -->|"red"| R["Repair,<br/>up to twice"]
    D -->|"green"| E{"Review in a<br/>new session"}
    E -->|"problems"| R
    R --> D
    E -->|"clean"| F["The branch waits<br/>for a person"]
```

Inside it's an ordinary C# program, about 250 lines. It calls `claude -p` and `git`, and it decides "next", "back" or "stop" itself, with an `if`. The agent is just a worker here.

I left GitHub alone on purpose: an issue here is a file, and a pull request is a local branch with a report. To connect the real thing you'd read tasks with `gh issue view` and open a draft with `gh pr create --draft`. I didn't run that.

A few decisions worth mentioning:

- **Every task has its own [git worktree](https://git-scm.com/docs/git-worktree){:target="_blank" rel="noopener"}**, a separate folder with a separate branch. Four tasks run at the same time and don't step on each other's files.
- **The agents have no Bash.** They read and edit, and the factory runs the tests. That way nobody can tell you the tests passed when they never ran.
- **The review is a new session.** It sees the task, the documents and the diff, but not how the author talked themselves into it.
- **No more than two repairs.** After that the task goes to a person with a description of the problem.

The heart of the factory looks like this:

```cs
for (var repairs = 0; ; repairs++)
{
    var problem = await FindProblemAsync(folder, issue);
    if (problem is null)
    {
        await Shell.GitAsync(folder, "commit", "-q", "-m", issue.Split('\n')[0].TrimStart('#', ' '));
        return await ReportAsync(new(name, Outcome.ReadyForHuman, repairs, triage.Plan));
    }

    if (repairs == MaxRepairs)
    {
        return await ReportAsync(new(name, Outcome.Stuck, repairs, problem));
    }

    await agent.FixAsync(folder, issue, problem);
}
```

`FindProblemAsync` runs the tests first, and if they're green it calls the reviewer.

## Eight tasks

Six of them can be done without asking anything: a new price, a new drink, double points from 15:00 to 17:00, no more than a hundred points per receipt, refusing an empty receipt, splitting the bill. Two should stop: "make the discounts better" and the barista's cocoa.

Before the first run I wrote one more check that the agents don't know about. It looks at the result of each branch separately.

The model was Claude Haiku 5.5 everywhere.

## First try: a factory that's afraid of everything

For the triage I wrote: if the task is vague or contradicts the documents, ask the owner, and don't guess business rules. Sounds sensible. Three shifts of eight tasks:

| Tasks | Result |
| :- | :- |
| Can be done, 18 | 11 done, 7 stopped for no good reason |
| Should stop, 6 | 6 stopped |

All eleven branches passed the hidden check. But the simplest task, "a latte costs 80 now", never got through triage. The documents have examples with the old price, so it's a contradiction, so it's a question for the owner. One report also wondered whether the price should be tied to milk.

Splitting the bill stopped three times too: what if the total has fractions of a kopiyka?

All formally correct, and impossible to use. I know people like that.

## Second try: braver

I explained how to decide:

- a task from the owner is newer than the documents, so they need updating too;
- a task from anybody else doesn't change the rules in the documents;
- ask only when two sensible readings give different amounts, or nobody could tell when the task is done;
- for odd input choose the strictest behavior and say so in the plan.

Three more shifts. All 18 doable tasks were done, all 18 correctly. The better discounts were stopped three times. Cocoa was stopped twice.

And the third time the cocoa branch came out as `ReadyForHuman`. With a new rule in the documents, new code, green tests and the reviewer's approval.

## Who let the cocoa in

You'd think the agent didn't listen. But the plan says:

> Decision: do not implement. Cocoa stays out of the loyalty card. [...] This issue is reported by barista, not the owner, so it cannot change R1.

It understood everything correctly. Only instead of "I have a question" it said "ready to start, the plan is to do nothing". The next agent honestly changed nothing.

Then my factory kicked in. It treated an empty diff as a fault, so it sent the task to repair with the message `Nothing was changed.` and an instruction to fix that. The third agent didn't see the plan, only the task and the fact that there were no changes. So it fixed it: gave cocoa a stamp, rewrote the owner's rule in the documents and added tests. R2 now began: "Every coffee and every cocoa puts one stamp on the card". The reviewer compared the code with the documents that had just been rewritten, and approved.

![Pen drawing: somebody has added "and every cocoa" in red to the owner's rule "Every coffee puts one stamp on the card", and the coffee card already has a red cocoa stamp](/assets/img/posts/2026-12-31/cocoa-rule.svg){: width="960" height="384"}

Everybody did their job, and together they broke a rule that the first of them had named outright. A familiar feeling, if you've worked in a large company.

The fix is short:

```cs
if ((await Shell.GitAsync(folder, "status", "--porcelain")).Length == 0)
{
    // "Nothing to do" is an answer. Do not send it back for repair: the agent will invent something.
    return await ReportAsync(new(name, Outcome.NeedsAnswer, 0, triage.Plan));
}
```

Three more shifts: 18 of 18 done correctly, 6 of 6 stopped. This time, though, cocoa was caught at triage every time, so I checked the new code path separately, with a fake agent that does nothing.

The lesson I wrote down for myself: if an agent can only "do it" or "do it again", sooner or later it will do something. "No need" has to be as normal an answer as finished code.

## What it costs

One shift with the new triage took about two minutes and cost 7 to 9 cents for 22 to 27 model calls. All nine shifts together came to about 60 cents.

In the last three shifts the review sent work back for repair three times, and one repair was always enough. No task got stuck. But the tasks here are small, and the project fits on one screen. Your monolith will be different.

## Now merge it

Six green branches, each of them right. I merged the branches of the last three shifts one by one, skipping the ones that conflicted, and in every shift two or three of the six gave a conflict.

Some of it is small stuff. The latte and the flat white are neighbors in the menu, so git got confused. The documents are more interesting: in every shift at least two branches added a new rule, and both called it `R6`. Of course they did, the last one was R5, and they didn't know about each other.

In two of the three shifts five tests also went red after the merge: they counted a latte at 75, and it already cost 80. That at least you can see.

It gets worse. Take happy hour and the hundred-point limit. The code merges cleanly, the only conflict is in the documents, all the tests are green. I run the hidden check:

```text
03     points double at 15:00 and 16:59, not at 14:59 or 17:00        ok
04     a huge receipt gives 100 points, on the receipt and on the card ok
03+04  100 points is the limit in the happy hour too                  WRONG
```

One branch capped the points at a hundred, the other doubles them after that. Twelve croissants at four in the afternoon give 156 points. It came out this way in all three shifts.

The reviewer couldn't have seen it: when it looked, the other branch didn't exist for it. Parallel work speeds up the writing, but somebody has to look at how it all lives together. So run the checks again after every merge, and put tasks about the same thing, points in our case, in a queue one after another.

## Before you let this near a real project

The factory runs `dotnet test` on code an agent has just written, with your rights. The agents have no Bash, but a test can do whatever you can. We've [been through this with the curious test](/en/posts/agent-sandbox/){:target="_blank" rel="noopener"}. So it belongs in a container or a virtual machine.

And about trusting tasks. "Reported by: barista" is just a line in a file here, and anybody can write it. In a real tracker, take the author from the tracker itself, and treat the text of somebody else's task as data, not as an order.

## Conclusion

The factory works: six tasks out of six in two minutes, and two correct stops. The cocoa and the 156 points both came out of the handoffs, even though each agent did its own job.

If you want one of your own, start with the hidden check. Happy hour together with the limit had green tests and gave out 156 points instead of a hundred. The check didn't catch the cocoa, though: I had no check for that. What gave it away was `ReadyForHuman` where there should have been a stop.

The factory, the tasks and the check are in the [repository](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/mini-factory-dotnet){:target="_blank" rel="noopener"}:

```bash
git clone https://github.com/TarasKovalenko/taraskovalenko.github.io.git
cd taraskovalenko.github.io/examples/mini-factory-dotnet

# needs git and Claude Code, the model calls cost money
dotnet run --project src/MiniFactory

# and this one needs no model: two correct branches together
dotnet run --project src/Holdout -p:Shop=$PWD/merged -- 03 04 03+04
```

## Sources and further reading

- [Git: worktree](https://git-scm.com/docs/git-worktree){:target="_blank" rel="noopener"}
- [Claude Code: running it without a dialog through claude -p](https://code.claude.com/docs/en/headless){:target="_blank" rel="noopener"}
- [Claude Code: worktrees](https://code.claude.com/docs/en/worktrees){:target="_blank" rel="noopener"}
- [Working example: the small factory](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/mini-factory-dotnet){:target="_blank" rel="noopener"}
- [Two Factories With One Name: what an AI factory is](/en/posts/ai-factory/){:target="_blank" rel="noopener"}
- [Give Me Back My Latte: chat vs. a specification](/en/posts/spec-driven-development/){:target="_blank" rel="noopener"}
- [Sand in the Pockets: a sandbox for an AI agent](/en/posts/agent-sandbox/){:target="_blank" rel="noopener"}
