---
title: "Two Factories With One Name: What an AI Factory Is"
description: "NVIDIA uses the name for a data center, developers use it for a line that takes a task to a pull request. Both meanings, the levels of automation, and why ten agents don't give you ten times more."
author: Taras Kovalenko
date: 2026-12-29 17:18:00 +0200
categories: [AI, .net, C#]
tags: [AI, LLM, AI Agents, AI Factory, Software Factory, Code Review]
mermaid: true
lang: en
locale: en_US
translation_key: ai-factory
translation_status: reviewed
permalink: "/en/posts/ai-factory/"
---

Ask two people what an AI factory is. One will point at a building with its own power substation. The other will open a terminal where five agents are fighting over one `dotnet test`. They're both right, and that's the awkward part.

Let's sort out who means what, and then look inside the second factory: what moves along the belt, where it stops, and whether you need one at home.

![A pen drawing: a huge data center and a small shed with the same AI FACTORY sign. The shed is plugged into the data center with an extension cord, and a person with a laptop sits next to it](/assets/img/posts/2026-12-29/two-factories.svg){: width="960" height="372"}

## The factory that makes tokens

The first meaning is pushed by NVIDIA. For them an AI factory is [specialized computing infrastructure](https://www.nvidia.com/en-us/glossary/ai-factory/){:target="_blank" rel="noopener"} for the whole life of a model, from preparing data to answering users. The product of this factory is "intelligence", and it's measured in tokens.

Put simply, it's a data center where electricity and data go in and tokens come out. If somebody says "we're building an AI factory" and the words "megawatt" or "rack" are nearby, this is the one they mean. We don't need to go there, we're this factory's customers.

## The factory that makes code

The second meaning is closer to us: a production line where agents take a task from its description to a finished change. "Software factory" is the more precise name, but in conversation it's often just "the factory".

The name is older than most of its fans. [Hitachi took it first, in 1969](https://en.wikipedia.org/wiki/Software_factory){:target="_blank" rel="noopener"}, for its Hitachi Software Works. Back then the line was made of people and processes. Now there are agents on the belt.

It looks roughly like this:

```mermaid
flowchart LR
    A["Task"] --> B{"Is it<br/>clear?"}
    B -->|"no"| Q["Question<br/>for a person"]
    B -->|"yes"| C["Agent<br/>writes code"]
    C --> D{"Tests"}
    D -->|"failed"| C
    D -->|"green"| E{"Review by<br/>another agent"}
    E -->|"problems"| C
    E -->|"clean"| F["A person<br/>merges"]
```

The coding agent takes up one rectangle here. The rest is checks and forks, and you're the one who has to write them. Without them it's just several open terminals.

## How much of the human is left

Dan Shapiro, the CEO of Glowforge, sorted this [into levels, like self-driving cars](https://www.danshapiro.com/blog/2026/01/the-five-levels-from-spicy-autocomplete-to-the-software-factory/){:target="_blank" rel="noopener"}. In my retelling:

| Level | Car | You |
| :-: | :- | :- |
| 0 | your parents' Volvo | write it yourself, sometimes accept a suggestion |
| 1 | cruise control | hand off small things: a test, a comment |
| 2 | autopilot on the highway | work with the AI as a pair |
| 3 | a Waymo with a safety driver | read diffs all day |
| 4 | a robotaxi | write a spec, leave, check the tests 12 hours later |
| 5 | not really a car any more | give it a spec, get a program |

Shapiro says that for many people level three feels like things got worse, and that almost everyone tops out there. Level five he calls the Dark Factory. The example comes from Fanuc, where robots build robots and [can run unsupervised for up to 30 days](https://en.wikipedia.org/wiki/Lights_out_(manufacturing)){:target="_blank" rel="noopener"}. They turn off the lights because there's nobody to look. According to their vice president, the heating too.

## Why ten agents aren't ten times more

Level three is easy to calculate. I wrote a small model: agents make pull requests, one person reviews them. There's no AI in it, only arithmetic. The numbers are mine too, for the sake of the example: a task takes an agent an hour, a review takes twenty minutes, the working day is eight hours.

```text
A person looks at everything
agents  made  merged  waiting
     1     8       7        1
     3    24      21        3
     5    40      21       19
    10    80      21       59
```

After the third agent the number of merged changes stops growing. It's twenty-one, even if you start a hundred agents. Only the queue changes, and it'll still be there tomorrow morning.

Here's what happens if you change the review and leave the agents alone:

| Ten agents, one reviewer | Merged in a day | Waiting |
| :- | :-: | :-: |
| A person looks at everything for 20 minutes | 21 | 59 |
| Reviews are twice as short | 42 | 38 |
| A person looks at every second change | 61 | 19 |

The last row looks best, and that's the place to get suspicious. Half of the changes went into `main` and no person saw them. The model counts what was merged, it has no idea whether it works. To look less often you need checks that you really trust.

To play with your own numbers:

```bash
git clone https://github.com/TarasKovalenko/taraskovalenko.github.io.git
cd taraskovalenko.github.io/examples/ai-factory-queue-dotnet

dotnet run --project src/FactoryQueue 30 15
```

The first number is minutes per task, the second is minutes per review.

## What happens when the lights go off

The StrongDM team [described their factory](https://factory.strongdm.ai/){:target="_blank" rel="noopener"} in February 2026. The rules are short: code must not be written by humans, code must not be reviewed by humans.

It sounds like the start of a bad story, so it's interesting what they have instead of review. Tests that live next to the code didn't suit them, because an agent can rewrite the code just to pass the test. So they keep scenarios, end-to-end user stories, often outside the codebase. For Okta, Jira, Slack and other services they built copies, to run thousands of scenarios an hour without breaking anything real.

I'd steal the scenario idea even for a factory with all its lights on. In the [article about the AI SDLC](/en/posts/ai-sdlc/){:target="_blank" rel="noopener"} an outside check like that caught a mistake that both the tests and the review had missed.

There's also advice about money: if you haven't spent at least a thousand dollars on tokens today per engineer, your factory has room for improvement. Simon Willison [did the math](https://simonwillison.net/2026/Feb/7/software-factory/){:target="_blank" rel="noopener"}: that's about twenty thousand a month per person, and at that price the approach interests him far less. Me too. The first factory in this article surely doesn't mind.

## Do you need a factory

I'd look at my tasks first and at the tools later:

- **Are they alike?** A production line likes repetition: update a dependency, add a field, fix a small bug. For a task you do once a year, building the belt takes longer.
- **Are they clear without you?** If half of the details live in a chat and in a colleague's head, the agent will start making things up.
- **Will you believe green tests?** If you click through everything by hand afterwards anyway, the factory will only deliver work to you faster.

If it's yes three times, start with one belt and one agent. When it sits idle because you review so quickly, add a second. Most people, I suspect, won't get to the second one soon.

There are ready-made parts too. GitHub, for one, has [Agentic Workflows](https://github.github.com/gh-aw/){:target="_blank" rel="noopener"}, where GitHub Actions starts the agent. But the forks, "ask a person or keep going", are still yours to think through.

## Conclusion

When you hear "AI factory", ask what comes out of the gate: tokens or pull requests. You'll know right away what the conversation is about and how much it costs.

And if you want the second kind for yourself, first count how many changes a day you can read well enough to answer for them later. It won't ship more than that, however many agents you put in.

## Sources and further reading

- [NVIDIA: What Is an AI Factory?](https://www.nvidia.com/en-us/glossary/ai-factory/){:target="_blank" rel="noopener"}
- [Dan Shapiro: The Five Levels, from Spicy Autocomplete to the Dark Factory](https://www.danshapiro.com/blog/2026/01/the-five-levels-from-spicy-autocomplete-to-the-software-factory/){:target="_blank" rel="noopener"}
- [StrongDM: Software Factories and the Agentic Moment](https://factory.strongdm.ai/){:target="_blank" rel="noopener"}
- [Simon Willison on the StrongDM factory](https://simonwillison.net/2026/Feb/7/software-factory/){:target="_blank" rel="noopener"}
- [Working example: the queue model in C#](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/ai-factory-queue-dotnet){:target="_blank" rel="noopener"}
- [Is Cocoa a Coffee? The AI SDLC on one feature](/en/posts/ai-sdlc/){:target="_blank" rel="noopener"}
