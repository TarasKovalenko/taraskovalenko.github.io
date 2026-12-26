---
title: "A Box Labeled Misc: Skills for an AI Agent and Why It Misses Them"
description: "What a skill is, how to write one for code review, and why the agent ignores it. We compare three descriptions on a real agent and add skills to our own C# harness."
author: Taras Kovalenko
date: 2026-12-26 11:38:00 +0200
categories: [AI, .net, C#]
tags: [AI, LLM, AI Agents, Skills, Claude Code, Codex, Harness]
mermaid: true
lang: en
locale: en_US
translation_key: agent-skills
translation_status: reviewed
permalink: "/en/posts/agent-skills/"
---

Almost every home has a box labeled "Misc". It holds the exact cable you need right now. You'll never know, because you'll start with the box labeled "Cables" and then go out and buy a new one.

Skills for an AI agent work the same way. You can write a great set of instructions, put it in the project, and the agent will walk right past it. Because the box says "Helps with code".

In the [article about hooks](/en/posts/agent-hooks/){:target="_blank" rel="noopener"} we forced the agent to do things that can't be forgotten. Today we'll teach it something it has no way of knowing: the rules of one particular coffee shop. And we'll see how a single line of description decides whether it reads them at all.

## What a skill is

It's a folder with a `SKILL.md` file. A name and a description at the top, plain text below: what to do and in what order. Other files can sit next to it, such as a reference or a script.

Why not put it all in `CLAUDE.md`? Because that goes into the context of every session. The review rules would ride along even when you're only asking what a method does. A skill loads in parts:

```mermaid
flowchart LR
    A["Name and description<br/>always in context"] -->|"task looks similar"| B["SKILL.md<br/>full instructions"]
    B -->|"details needed"| C["Other files<br/>references, scripts"]
```

So at first the model sees only the label on the box. That's what it uses to decide whether to open it.

The format is [open](https://agentskills.io/specification){:target="_blank" rel="noopener"}, and both Claude Code and Codex understand it. They do look for skills in different folders, more on that below.

## Writing a review skill

Our coffee shop has rules, and you can't see all of them in the code. Here's `money-rules.md`:

```markdown
# Money rules

- Every `Math.Round` names its `MidpointRounding`. Bonus points use `AwayFromZero`.
- One receipt never gives more than 100 bonus points, whatever the promotion.
- A change to bonus points comes with a test for an amount that lands exactly on a half, such as 25 UAH.
- Changes to `TaxCalculator.cs` need a note that accounting agreed.
```

And here's the skill itself, `.claude/skills/review-change/SKILL.md`:

```markdown
---
name: review-change
description: Reviews changes to the coffee shop code against the shop's own rules for money, bonus points and tests. Use for any question about a change, for example to review a diff, check whether it can be committed or merged, or find out what is wrong with it.
---

# Review a change

1. Read the diff. Review only what changed.
2. Read [money-rules.md](money-rules.md) and check every rule against the diff.
3. Look for a test that would fail without the change.

Start the answer with one line: `READY` or `NEEDS WORK`.
Then list the problems, worst first. For each one give the file, the line and the rule it breaks.
Do not praise the code and do not comment on style, the formatter does that.
```

These rules are short enough to go straight into `SKILL.md`. I moved them out to show the third level. In real life you'd do that with long references, and the docs suggest [keeping `SKILL.md` under 500 lines](https://code.claude.com/docs/en/skills#add-supporting-files){:target="_blank" rel="noopener"}.

The line about praise earns its place too. Without it, a review easily turns into a thank-you note.

## What the skill changes

This is the change up for review: happy hour, triple points.

```cs
// Happy hour: triple points from 15:00 to 17:00.
public static decimal HappyHourPointsFor(decimal amountUah)
{
    var points = amountUah / 10m * 3;
    return Math.Round(points);
}
```

It has several problems. On a 75 UAH receipt, `Math.Round` without a mode rounds 22.5 to 22, not 23. There are no tests. The 25 UAH test from the rules wouldn't catch this one, by the way: 7.5 becomes 8 in both modes. Nobody checks the hours from the comment. And there's one you can't see in the code: a 400 UAH receipt gives 120 points, and the shop never gives more than a hundred.

I ran Claude Haiku 5.5 through `claude -p`, each time on a fresh copy of the project.

First I removed the skill and asked for a review. The model found the rounding, the hours and the missing tests. A good review. Not a word about the hundred-point limit, and how would it know?

With the skill, the answer started with `NEEDS WORK`, and the limit was the second item:

> `HappyHourPointsFor` has no cap, so a receipt of 400 UAH gives 120 points. The rule says one receipt never gives more than 100 bonus points, whatever the promotion.

The model didn't get any smarter. Somebody showed it the rules.

## The one line that decides everything

Now the interesting part. I left the body of the skill alone and changed only the description. There were three versions:

1. `Helps with code.` The "Misc" box itself.
2. What the skill does and when to use it: "when asked to review a diff, a commit or a pull request, or to say whether a change is ready to merge".
3. The one above: "for any question about a change", with examples about committing, merging and "what is wrong with it".

I ran the first two five times on each of four requests, and counted how often the model called the skill on its own:

| Request | "Helps with code" | Description 2 | Description 3 |
| :- | :-: | :-: | :-: |
| Review my uncommitted change | 0 of 5 | 5 of 5 | 2 of 2 |
| Is it ready to merge? | 0 of 5 | 5 of 5 | 2 of 2 |
| Can I commit this? | 0 of 5 | 2 of 5 | 5 of 5 |
| Look at git diff. Anything wrong? | 0 of 5 | 2 of 5 | 4 of 5 |

Twenty requests, and the first description never worked. Twice the model did stumble on `money-rules.md` by itself while looking through the project files. I wouldn't count on it, although cables do turn up in "Misc" by accident too.

The second description looks decent, I'd have approved it in a review. It even mentions a commit, but only as a thing to review. And a person asks "can I commit this?" To us it's obviously the same question. To the model it's a matter of luck. The third description almost fixed it.

This is a small sample on one model, so don't turn it into percentages. The experiment itself is cheap, though: the sixty-odd runs for this article cost about a quarter of a dollar.

Check the other side as well. I also asked what `TaxCalculator` does, and the skill didn't start with any of the descriptions. That's how it should be: a box labeled "Always open" is no better than "Misc".

### When a skill stays silent

First ask the agent which skills it can see. If yours isn't there, check the folder and the name first. If it is, rewrite the description in the words you really use when you ask. Put the main thing first: Claude Code [cuts the description at 1,536 characters](https://code.claude.com/docs/en/skills#frontmatter-reference){:target="_blank" rel="noopener"}, and when you have a lot of skills, the descriptions of the least used ones [drop out of the list](https://code.claude.com/docs/en/skills#skill-descriptions-are-cut-short){:target="_blank" rel="noopener"}.

And if you'd rather not wait for the model to guess, type `/review-change`. With the "Helps with code" description that worked three times out of three, because the model no longer has to choose.

## Skills in your own harness

If you've built [your own harness](/en/posts/what-is-harness/){:target="_blank" rel="noopener"}, adding skills to it isn't hard. You need a list for the system prompt and a tool that returns the full text:

```cs
public string Listing() =>
    string.Join('\n', _skills.Values
        .OrderBy(s => s.Name, StringComparer.Ordinal)
        .Select(s => $"- {s.Name}: {s.Description}"));

[Description("Loads the full instructions of a skill. Call it before you start a task that matches a skill.")]
public string LoadSkill([Description("Skill name from the list.")] string name)
{
    var lines = File.ReadAllLines(Path.Combine(Find(name).Folder, "SKILL.md"));
    return string.Join('\n', lines.Skip(1).SkipWhile(l => l != "---").Skip(1)).Trim();
}
```

There's a third method, `ReadSkillFile`, for the files next to it. It checks that the path stays inside the skill folder, otherwise the model could read anything through `../../`.

You can see what goes into the context, and when, without a model:

```bash
git clone https://github.com/TarasKovalenko/taraskovalenko.github.io.git
cd taraskovalenko.github.io/examples/agent-skills-dotnet

dotnet run --project src/SkillHarness
```

```text
Always in the prompt:    267 chars
Loaded on request:       430 chars, SKILL.md
Loaded if needed:        350 chars, money-rules.md
```

With `-- --ollama` the same thing goes to a local `qwen3:8b`. This is where it gets funnier. With description 2 it opened the skill in two runs out of five. With description 3, the best one for Haiku, it never did. So test the description on the model you actually use.

Without the skill its reviews were decent, by the way: it noticed the rounding. But in both runs where it opened the skill, it answered `READY`, no issues found. It hadn't read `money-rules.md`, which didn't stop it from writing in one of them that the change "aligns with the money rules".

I added a `--by-hand` flag: the harness puts the skill text into the request itself, roughly like `/review-change` does. The model still didn't open the rules file in any of three runs. In one it did cite a rule about method names, which we don't have.

Then I moved the rules straight into `SKILL.md`. All three times the model found both the rounding and the missing test for 25 UAH. Every report did start with `READY`, followed by a list of problems. I've seen that style of review before, but I wouldn't rush to merge.

So for a small model I'd keep everything in one file and call the skill by hand.

## Where a skill won't help

A skill is still a request. The model may not open it, or may skip an item. If a rule must never be broken, it belongs in a [hook](/en/posts/agent-hooks/){:target="_blank" rel="noopener"} or a test. The hundred-point limit is better off in a test too, and the skill can remind you to write one.

For a skill that does something in the outside world, like shipping a release, add `disable-model-invocation: true`. Then [only you can start it](https://code.claude.com/docs/en/skills#control-who-invokes-a-skill){:target="_blank" rel="noopener"}. You don't want the agent heading to production because the code looked ready to it.

And be careful with other people's skills, because they can hold more than text. In Claude Code a skill can [grant itself tools](https://code.claude.com/docs/en/skills#pre-approve-tools-for-a-skill){:target="_blank" rel="noopener"} through `allowed-tools`, and with `claude -p` that applies even in a folder you never said you trust. It can also [run a command](https://code.claude.com/docs/en/skills#inject-dynamic-context){:target="_blank" rel="noopener"} while it loads, before the model reads anything. Permission rules do check that command, but `PreToolUse` doesn't fire for it, so our doorman from the last article won't see it. There's a separate event for those commands, `PreSkillShellCommand`, which [needs version 2.1.332](https://code.claude.com/docs/en/hooks#preskillshellcommand){:target="_blank" rel="noopener"} or newer. So read someone else's `SKILL.md` with your own eyes, it's usually short.

## What about Codex?

The format is the same, but [the folder is different](https://learn.chatgpt.com/docs/build-skills#where-to-save-skills){:target="_blank" rel="noopener"}: `.agents/skills` instead of `.claude/skills`. To call it by hand, use `$review-change`.

There's one important difference. Since version 0.176.0, Codex CLI [doesn't show descriptions to the model by default](https://learn.chatgpt.com/docs/build-skills#skill-descriptions-in-codex-cli){:target="_blank" rel="noopener"}, only names and paths. So our whole table doesn't apply there, and the name decides. `review-change` is still clear, `helper` or `utils` isn't. You can bring descriptions back with `omit_skill_descriptions = false` under `[features]` in `~/.codex/config.toml`.

## Conclusion

If you're pasting the same instructions into the chat for the second time, make them a skill. Spend half the time on the text and the other half on one line of description. Then open a new session, ask in ordinary words, and see whether the agent picked it up.

And do sort out that "Misc" box. The cable's in there.

The skill, the rules, the harness and the tests are in the [repository](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/agent-skills-dotnet){:target="_blank" rel="noopener"}.

## Sources and further reading

- [Claude Code: skills](https://code.claude.com/docs/en/skills){:target="_blank" rel="noopener"}
- [Agent Skills: format specification](https://agentskills.io/specification){:target="_blank" rel="noopener"}
- [Anthropic: how to write skills](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices){:target="_blank" rel="noopener"}
- [Codex: skills](https://learn.chatgpt.com/docs/build-skills){:target="_blank" rel="noopener"}
- [Runnable example: a skill and a harness in C#](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/agent-skills-dotnet){:target="_blank" rel="noopener"}
- [Asking or enforcing: hooks for an AI agent](/en/posts/agent-hooks/){:target="_blank" rel="noopener"}
- [A model without hands: what a harness is](/en/posts/what-is-harness/){:target="_blank" rel="noopener"}
