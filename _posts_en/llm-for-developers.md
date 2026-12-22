---
title: "Backups Must Be Eaten with Sour Cream: What an LLM Is, and Who Claude Code, Codex and Copilot Are"
description: "What an LLM is, how a model differs from a chat and an agent, and who Claude Code, Codex, Copilot and Cursor are. With C# examples and soup."
author: Taras Kovalenko
date: 2026-12-21 10:00:00 +0200
categories: [AI, engineering practices]
tags: [AI, LLM, AI Agents, Claude Code, Codex, GitHub Copilot, developer experience]
mermaid: true
lang: en
locale: en_US
translation_key: llm-for-developers
translation_status: reviewed
permalink: "/en/posts/llm-for-developers/"
---

"Backups must be eaten with sour cream." That sentence came from a language model we're about to write in C#. Flawless grammar, confident tone, poor backups.

It's a silly line, but it helps explain how the big models work, and why they'll sometimes recommend a NuGet package that never existed with the same calm. After that we'll sort out the names, because "I asked Copilot, it's on Claude, but not Claude Code" sounds like a diagnosis.

Yes, I know, everyone has already written about AI, including your uncle on Facebook. But ask your team how a model differs from an agent, and enjoy the silence.

## A language model made of five sentences

Take five sentences about soup and databases. For each word, remember which words followed it. Then start somewhere and keep picking one of the possible next words at random.

```cs
var text = """
    soup must be simmered for two hours .
    soup must be eaten with sour cream .
    migrations must be run at night .
    migrations must be run after a backup .
    backups must be tested before Friday .
    """;

var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

// remember what followed each word
var next = words.Zip(words.Skip(1)).ToLookup(p => p.First, p => p.Second);

var random = new Random(42);

foreach (var start in new[] { "soup", "migrations", "backups", "migrations", "soup" })
{
    var word = start;
    while (word != ".")
    {
        Console.Write(word + " ");
        var options = next[word].ToArray();
        word = options[random.Next(options.Length)];
    }
    Console.WriteLine();
}
```

Save it as `soup.cs` and run `dotnet run soup.cs` (you need .NET 10 or newer). I got this:

```text
soup must be simmered for two hours
migrations must be run at night
backups must be eaten with sour cream
migrations must be simmered for two hours
soup must be tested before Friday
```

The first two lines are sensible. The rest were built by exactly the same rules: "backups" was always followed by "must", "must" by "be", and "be" was once followed by "eaten". The program didn't notice it had walked out of the server room and into the kitchen. It has no idea what a kitchen is. It does have enough confidence for a whole consultant.

## So what does a real LLM do

An LLM (large language model) also continues text one piece at a time. The piece is called a token: a word, part of a word, or a punctuation mark. For English, [OpenAI's rule of thumb](https://help.openai.com/en/articles/4936856-what-are-tokens-and-how-to-count-them){:target="_blank" rel="noopener"} is about four characters per token. Other languages differ.

What separates it from our toy is scale. We look at one previous word, while an LLM takes into account all the text it was given: your request, the code, the error log, earlier replies. Instead of a "what followed what" table it has a neural network trained on an enormous amount of text and code. Then it gets extra training to follow instructions, which is why it answers your question rather than adding ten similar ones.

That's enough to explain someone else's regex, translate a method from Java to C#, or find the line in a stack trace you've scrolled past three times. Continuing code well takes learning a lot of patterns about how code is put together. A model like that won't mix up soup and migrations.

The mechanism is still there, though: it produces a plausible continuation. Plausible and true often match, and that's exactly why we relax. If a library has `GetAsync` and `PostAsync`, then `PatchManyAsync` looks perfectly natural. Nothing in the text tells you nobody ever wrote it. The compiler, luckily, has principles and is immune to charm.

Dates are another trap. A model's knowledge ends on the day its training did. A fresh example is waiting in the table below.

## Why a developer would want one

Give an LLM the work that takes a while to write but is easy to check.

Tests for a date parser are boring to write, but they run in a second. You always write them anyway, right? A SQL query with three `JOIN`s can be tried on a test database. A model can summarize an unfamiliar legacy service in a minute, and you go read two specific files instead of all two hundred.

It's worse where a mistake shows up a month later. Tax calculations, access rights, deleting data. Everything that's such a pleasure to deploy on a Friday evening, in short. You can ask for a draft, but checking it will take as long as the work would have. So sometimes it's simpler to just write it yourself.

And some things the model just can't know. Why must nobody touch the `Status2` field? Because in 2019 a customer started depending on it, and that customer still pays. The code doesn't say a word about this, so go ask Oleh from the accounting integration. Nobody has replaced Oleh yet.

So here's a career tip for 2027: be a bit of an Oleh. Know something about your project that's in neither the code nor the model. An agent can read the whole repository in a minute, but it'll only learn why `Status2` is off-limits from you.

## The colleague in a windowless room

Now the names. Picture a very well-read colleague locked in a room with no windows. You can only talk by passing notes under the door. They've read half the internet, but they can't see your screen, can't open a file, and forget everything the moment they hand over an answer. So every new note has to come with the whole previous correspondence attached.

That's the **model**. Claude Opus, GPT, Gemini. Text in, text out.

A **chat** is a comfortable gap under the door. ChatGPT or Claude, whether in a browser, a desktop app or on your phone, attach the earlier notes for you, so it feels like the colleague remembers you. In an ordinary conversation, you're still the one carrying code back and forth.

An **agent** is what you get when an assistant with a laptop is posted at the door. The colleague writes: "open `OrderService.cs`". The assistant opens it, slides the contents under the door, and gets the next note: "change line 48 and run the tests". Round and round until the job is done. The assistant is an ordinary program. The clever notes come from the model.

```mermaid
flowchart LR
    Y["You"] -->|task| P["Agent program"]
    P -->|"text: task, files, results"| M["Model"]
    M -->|"requests: open, change, run"| P
    P -->|executes| R["Files, terminal, tests"]
    R -->|result| P
    P -->|done| Y
```

The program around the model is called a harness. It has [its own article](/en/posts/what-is-harness/){:target="_blank" rel="noopener"}, where we build one.

## One bug, two ways

A coffee shop awards bonus points and rounds them to whole numbers. A customer complains: 3.5 points became 4, but 2.5 somehow became 2. They suspect a conspiracy.

```cs
Console.WriteLine(Math.Round(2.5m)); // 2
Console.WriteLine(Math.Round(3.5m)); // 4
```

There isn't one. By default, `Math.Round` in .NET rounds halves to the nearest even number. If the coffee shop wants the rounding we learned at school, the code has to say so:

```cs
Console.WriteLine(Math.Round(2.5m, MidpointRounding.AwayFromZero)); // 3
```

In a chat, you find the method, copy it and describe the problem. The model suggests that same `AwayFromZero`. You paste it in, run the tests, one fails, you copy the error back. It works, but you've become the courier. Ten years of experience, and here it is, the peak of your career: Ctrl+C, Ctrl+V.

With an agent in the project folder, you can write something else:

> 2.5 bonus points round to 2 but should round to 3. Find where we round bonus points, add a failing test first, then fix it. Don't touch tax rounding.

It can search the project for `Math.Round` on its own, find two more places with the same problem, run the tests and show you a diff. Your job is to read that diff. The last sentence of the request matters most, by the way: without it, an eager assistant may well "fix" the taxes while it's there. Accounting won't be grateful.

## Who is who

As of December 2026:

| Name | What it is | Whose models are inside |
|---|---|---|
| ChatGPT | OpenAI's app, which started as a chat | OpenAI |
| Codex | OpenAI's coding agent: terminal, IDE, cloud, ChatGPT app | OpenAI by default, the terminal version can use others |
| Claude | both Anthropic's chat and its model family (Opus, Sonnet, Haiku, Fable) | Anthropic |
| Claude Code | Anthropic's agent: terminal, VS Code, JetBrains, desktop, browser | Anthropic |
| GitHub Copilot | editor suggestions, chat, terminal, and an agent that can take an issue and return a pull request | OpenAI, Anthropic, Google, xAI and others, depending on your plan |
| Cursor, now Grok Build | a code editor with an agent, plus a terminal version | SpaceX's Grok and Composer, plus Claude, GPT, Gemini and others |

The last row is the date trap I promised. In August, Cursor was [bought by SpaceX](https://cursor.com/blog/joining-spacex){:target="_blank" rel="noopener"}, and on November 30 it was [renamed Grok Build](https://grok.com/news/cursor-is-now-grok-build){:target="_blank" rel="noopener"}. A model trained before the rename, with no web search, doesn't know about it and will tell you about Cursor as if nothing happened.

The names do their best to confuse you anyway. Each of these companies must have a person in charge of that, and they've earned their bonus. Claude is a chat and a set of models. Grok is a model and part of an editor's name. In 2021 Codex was an OpenAI model, and now it's an agent. Copilot may be answering you in Claude's voice.

So "Claude is better than Copilot" doesn't mean anything. It's like comparing an engine to a taxi. Two questions are more useful: which model is answering, and what is the program around it allowed to do? In a chat, a model can only advise you to run the migration. In an agent, that same model may run it.

## Where to start

If you haven't used any of this... oh, who am I kidding. Every homemaker has already planned a week of dinners with ChatGPT and argued with it about soup. But if you're that one last developer waiting for the fad to pass, start with a chat. Ask it to explain a piece of code you know well. You'll quickly see where the model gets it right and where it confidently makes things up.

Then pick an agent that works in your editor or terminal. Make the first task small, on its own branch, with tests you can run in one command. Which agent you choose hardly matters at the start. The habit of reading the diff will outlive any rename. So will the "Accept all" button, sadly.

Do three things before the first run. Find out whether your company allows sending code to an outside provider. Keep passwords and keys away from the chat and from any folder the agent can see. And don't give it production access, even if it asks very politely.

## Conclusion

An LLM continues text. It does this so well that it's easy to forget: truth isn't included in the box. A chat lets it talk to you, an agent gives it hands, and the product itself may change its name before your annual plan runs out. Just ask Cursor users.

So instead of "which AI is best", ask which model is inside, what it's allowed to do, and who will check the result. For now the last one has a single answer, and you won't like it: you.

Will AI take your job? I don't know. It's already nibbling at the boring part, but it still won't get on a call with Oleh for you.

And test your backups before Friday. They're not great with sour cream.

## Sources and further reading

- [OpenAI: what tokens are and how to count them](https://help.openai.com/en/articles/4936856-what-are-tokens-and-how-to-count-them){:target="_blank" rel="noopener"}
- [Claude Code overview](https://code.claude.com/docs/en/overview){:target="_blank" rel="noopener"}
- [Codex CLI](https://learn.chatgpt.com/codex/cli){:target="_blank" rel="noopener"}
- [What is GitHub Copilot](https://docs.github.com/en/copilot/get-started/what-is-github-copilot){:target="_blank" rel="noopener"} and [the models it supports](https://docs.github.com/en/copilot/reference/ai-models/supported-models){:target="_blank" rel="noopener"}
- [Grok Build documentation (formerly Cursor)](https://docs.grok.com/build){:target="_blank" rel="noopener"}
- [AI Agent or Deterministic Workflow: What to Pick in .NET](/en/posts/ai-agent-or-workflow-dotnet/){:target="_blank" rel="noopener"}
- [Threat Modeling an AI Agent](/en/posts/ai-agent-threat-model/){:target="_blank" rel="noopener"}
