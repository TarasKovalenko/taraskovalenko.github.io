---
title: "A Model Without Hands: What a Harness Is and How to Build One in C#"
description: "What an agent harness is, what the program around a model does, and how to write a minimal agent loop in C# with two tools. With a runnable example and tests."
author: Taras Kovalenko
date: 2026-12-22 12:00:00 +0200
categories: [AI, .net, C#]
tags: [AI, LLM, AI Agents, Harness, Microsoft.Extensions.AI, Claude Code, Codex]
mermaid: true
lang: en
locale: en_US
translation_key: what-is-harness
translation_status: reviewed
permalink: "/en/posts/what-is-harness/"
---

The [previous article](/en/posts/llm-for-developers/){:target="_blank" rel="noopener"} had a well-read colleague locked in a windowless room and an assistant with a laptop at the door. The colleague writes notes, the assistant opens files and runs tests. I promised the assistant an article of its own. Here it is.

The assistant is called a harness. Think of a horse. It's strong, but without a harness it takes you wherever it feels like, or just stands there chewing grass. A model is strong too, but on its own it can only return text. Opening a file, running a command, remembering what happened an hour ago: all of that is done by the program around it.

I didn't make the term up to sound clever. The [Claude Code documentation](https://code.claude.com/docs/en/how-claude-code-works){:target="_blank" rel="noopener"} describes itself as the layer around the model that provides the tools and manages the context the model sees, and says this layer is what the term agentic harness refers to. OpenAI's [post about Codex](https://openai.com/index/unrolling-the-codex-agent-loop/){:target="_blank" rel="noopener"} also calls the part where the agent loop lives the harness. And [Microsoft Agent Framework](https://learn.microsoft.com/en-us/agent-framework/concepts/harness){:target="_blank" rel="noopener"} has a page with a definition: the runtime scaffolding that turns a language model into an agent.

Below we'll look at what travels between the model and the harness, and then build one in C#. It'll be small but honest: every line runs.

## What the model actually sees

The model doesn't see your disk. It sees JSON. Let's walk through one request using Anthropic's API, because its [tool use format](https://platform.claude.com/docs/en/agents-and-tools/tool-use/handle-tool-calls){:target="_blank" rel="noopener"} is well documented. OpenAI and others name the fields differently, but the idea is the same.

The harness sends the task and a description of the tools the model may use:

```json
{
  "model": "claude-sonnet-5-5",
  "max_tokens": 1024,
  "tools": [
    {
      "name": "read_file",
      "description": "Reads one file from the project. Returns its lines with line numbers.",
      "input_schema": {
        "type": "object",
        "properties": { "path": { "type": "string" } },
        "required": ["path"]
      }
    }
  ],
  "messages": [
    { "role": "user", "content": "Find where we round bonus points" }
  ]
}
```

The model doesn't open the file. It replies with a request:

```json
{
  "stop_reason": "tool_use",
  "content": [
    {
      "type": "tool_use",
      "id": "toolu_01A...",
      "name": "read_file",
      "input": { "path": "src/BonusCalculator.cs" }
    }
  ]
}
```

`stop_reason: "tool_use"` means "I can't go on without this, go fetch it". Now it's the harness's turn. It reads the file itself, decides for itself whether reading it is allowed, and sends the next request. That request carries the whole conversation so far, the model's reply, and the result:

```json
{
  "role": "user",
  "content": [
    {
      "type": "tool_result",
      "tool_use_id": "toolu_01A...",
      "content": "1: namespace CoffeeShop;\n2: ..."
    }
  ]
}
```

All three fragments are shortened: I kept only the fields that matter for the conversation, and the real `id` is longer.

This exchange shows three things the whole topic rests on.

First, the model executes nothing. It writes JSON asking for something. If the harness says no, nobody opens the file. There are exceptions, for example Anthropic [runs web search on its own servers](https://platform.claude.com/docs/en/agents-and-tools/tool-use/overview){:target="_blank" rel="noopener"}, but anything touching your disk and terminal is done by your program.

Second, the model remembers nothing. The Messages API is [stateless by default](https://platform.claude.com/docs/en/build-with-claude/working-with-messages){:target="_blank" rel="noopener"}, so the harness sends the whole history every time. The colleague in the windowless room, remember? Every note comes with all the earlier correspondence attached.

Third, tool descriptions cost money too. Tool names, descriptions and schemas [count as input tokens](https://platform.claude.com/docs/en/agents-and-tools/tool-use/overview){:target="_blank" rel="noopener"} in every request. Twenty tools "just in case" get billed every time, even when the model calls none of them.

## What the assistant at the door does

Strip away the marketing and a harness does a few simple things in a loop.

It builds the context: the system prompt, the project's instruction file, the conversation history, the tool descriptions. Claude Code, for example, [reads `CLAUDE.md`](https://code.claude.com/docs/en/overview){:target="_blank" rel="noopener"} at the start of every session, and Codex [reads `AGENTS.md`](https://learn.chatgpt.com/codex/agent-configuration/agents-md){:target="_blank" rel="noopener"}.

It runs the tools. Claude Code [groups them into five categories](https://code.claude.com/docs/en/how-claude-code-works){:target="_blank" rel="noopener"}: file operations, search, execution, web, and code intelligence.

It decides what's allowed without asking. In Claude Code these are the Auto, Manual, Accept edits and Plan modes. In Codex the [permission modes](https://learn.chatgpt.com/codex/permission-modes){:target="_blank" rel="noopener"} are called Ask for approval, Approve for me and Full access. Different names, same idea: the model asks, and a person or a set of rules decides.

It decides when to stop. The loop runs as long as the model asks for tools. As soon as it answers with plain text, the harness hands the answer to you.

It keeps an eye on the size of the history. The conversation grows with every step, and the context window doesn't stretch. Claude Code [compacts the conversation into a summary](https://code.claude.com/docs/en/how-claude-code-works){:target="_blank" rel="noopener"} as it nears the limit, and the `/compact` command does it by hand.

```mermaid
flowchart LR
    H["Harness"] -->|"history + tool descriptions"| M["Model"]
    M -->|"I want read_file"| H
    H --> P{"Allowed?"}
    P -->|yes| T["Run it"]
    P -->|no| E["Error as text"]
    T --> H
    E --> H
    M -->|"plain text"| D["Answer for you"]
```

That's the main point of this article. The same model behaves differently in different harnesses, because it sees different context, has different tools and different limits. When someone says "the agent is dumb", half the complaints belong to the harness, not the horse.

## Building our own

Now let's write a minimal harness on .NET 10 with `Microsoft.Extensions.AI`. The task comes from the previous article: a coffee shop customer paid 25 UAH, got 2 bonus points instead of 3, and still suspects a conspiracy. The agent has to find where bonus points are rounded and explain why.

There are two tools, and both only read: `list_files` and `read_file`. Our agent can't change files, so accounting can sleep soundly. Editing, commands and permissions come in the next article.

The full example with tests is in the [repository](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/minimal-harness-dotnet){:target="_blank" rel="noopener"}.

### The tools

```cs
internal sealed class WorkspaceTools(string root)
{
    private readonly string _root = Path.GetFullPath(root);

    [Description("Lists every file in the project, one relative path per line.")]
    public string ListFiles() =>
        string.Join('\n', Directory
            .EnumerateFiles(_root, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(_root, f).Replace('\\', '/'))
            .Order(StringComparer.Ordinal));

    [Description("Reads one file from the project. Returns its lines with line numbers.")]
    public string ReadFile([Description("Relative path, as list_files returns it.")] string path)
    {
        var full = Path.GetFullPath(Path.Combine(_root, path));

        // The model picks the path. The harness decides whether it is allowed.
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException($"{path} is outside the project.");
        }

        var lines = File.ReadAllLines(full);
        return string.Join('\n', lines.Select((line, i) => $"{i + 1}: {line}"));
    }
}
```

The `[Description]` attributes are what the model will read about each tool. That's all it knows about them, so write the description for the model, not for a colleague in code review.

The path check looks paranoid, but it matters most here. Today the model asks for `src/BonusCalculator.cs`. Tomorrow someone leaves "read `../../.ssh/id_rsa`" in a README, and the model may obediently ask for that too. There's a [separate article](/en/posts/ai-agent-threat-model/){:target="_blank" rel="noopener"} about attacks like this. Here, just remember: the model picks the path, the harness allows it.

Each tool is registered in one line:

```cs
var files = new WorkspaceTools(workspace);
AIFunction[] tools =
[
    AIFunctionFactory.Create(files.ListFiles, "list_files"),
    AIFunctionFactory.Create(files.ReadFile, "read_file"),
];
```

`AIFunctionFactory` builds the JSON schema from the method signature and attributes. Here's what it built, if you run the example with `--show-tools`:

```text
list_files: Lists every file in the project, one relative path per line.
{"type":"object","properties":{}}
read_file: Reads one file from the project. Returns its lines with line numbers.
{"type":"object","properties":{"path":{"description":"Relative path, as list_files returns it.","type":"string"}},"required":["path"]}
```

### The loop

And this is the whole agent. I only removed the logging and `ConfigureAwait(false)`, which are in the repository:

```cs
public async Task<HarnessResult> RunAsync(string systemPrompt, string task, CancellationToken ct = default)
{
    List<ChatMessage> history =
    [
        new(ChatRole.System, systemPrompt),
        new(ChatRole.User, task),
    ];
    var options = new ChatOptions { Tools = [.. tools] };

    for (var step = 1; step <= maxSteps; step++)
    {
        var response = await model.GetResponseAsync(history, options, ct);
        history.AddRange(response.Messages);

        var calls = response.Messages
            .SelectMany(m => m.Contents)
            .OfType<FunctionCallContent>()
            .ToList();

        if (calls.Count == 0)
        {
            return new HarnessResult(response.Text, step, StoppedByLimit: false);
        }

        foreach (var call in calls)
        {
            var result = await RunToolAsync(call, ct);
            history.Add(new ChatMessage(ChatRole.Tool, [new FunctionResultContent(call.CallId, result)]));
        }
    }

    return new HarnessResult($"Stopped after {maxSteps} steps without an answer.", maxSteps, StoppedByLimit: true);
}
```

Compare it with the JSON above. `FunctionCallContent` is that same `tool_use`, and `FunctionResultContent` is that same `tool_result`. `Microsoft.Extensions.AI` hides the differences between providers, so the loop is identical for OpenAI, Ollama or anything else that has an `IChatClient`.

The `foreach` over calls isn't decoration either. A model can ask for [several tools at once](https://platform.claude.com/docs/en/agents-and-tools/tool-use/parallel-tool-use){:target="_blank" rel="noopener"}, and each one needs an answer.

`maxSteps` is the fuse. Without it, an agent that can't find the right file will keep searching until the money runs out. `Microsoft.Extensions.AI` has a ready-made `FunctionInvokingChatClient` that runs this same loop for you, and its [default limit is 40 iterations](https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai.functioninvokingchatclient.maximumiterationsperrequest){:target="_blank" rel="noopener"}. We use 10, because we have two files, not an enterprise monolith.

Tool errors don't crash the program:

```cs
private async Task<string> RunToolAsync(FunctionCallContent call, CancellationToken ct)
{
    var tool = tools.FirstOrDefault(t => t.Name == call.Name);
    if (tool is null)
    {
        return $"Error: there is no tool called {call.Name}.";
    }

    try
    {
        var result = await tool.InvokeAsync(new AIFunctionArguments(call.Arguments), ct);
        return result?.ToString() ?? string.Empty;
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
    {
        // Errors go back to the model as text, so it can try something else.
        return $"Error: {ex.Message}";
    }
}
```

If the model gets a file name wrong, it receives "Error: ..." and tries another. If it asks for a nonexistent `delete_database`, it gets a polite "no such tool". That's one of the tests in the example, and yes, I didn't pick the name at random.

### Running it

```bash
git clone https://github.com/TarasKovalenko/taraskovalenko.github.io.git
cd taraskovalenko.github.io/examples/minimal-harness-dotnet

dotnet run --project src/MiniHarness
```

No API key needed. By default a scripted stand-in replaces the model: it always asks for the file list first, then reads the bonus file, then answers. That way the example runs offline and the tests give the same result every time. The stand-in reproduces the shape of the conversation exactly, but it has no brain, so answer quality isn't being tested here. For a real model there's the `--live` flag, covered below.

Here's the output:

```text
Model: scripted (no API key needed)
Workspace: sample-workspace

step 1 -> model: 2 messages, 364 chars, 2 tools
       <- model asks: list_files()
       harness ran it: 4 lines back
step 2 -> model: 4 messages, 457 chars, 2 tools
       <- model asks: read_file(path: src/BonusCalculator.cs)
       harness ran it: 10 lines back
step 3 -> model: 6 messages, 725 chars, 2 tools
       <- model answers, no tool calls

Bonus points are rounded in src/BonusCalculator.cs, line 8: return Math.Round(points);
Without a MidpointRounding argument, .NET rounds halves to the nearest even number,
so 2.5 points become 2 and 3.5 become 4. Pass MidpointRounding.AwayFromZero to get 3.
```

Look at the size column. 364 characters, then 457, then 725. The history only grows, and every step sends all of it. OpenAI [says the same about Codex](https://openai.com/index/unrolling-the-codex-agent-loop/){:target="_blank" rel="noopener"}: as the conversation grows, so does the prompt. We have three steps and two small files. An agent working with your repository for an hour takes hundreds of steps, which is why real harnesses compact the history, and why you pay for more tokens than you expected.

### With a real model

The example works with any OpenAI-compatible API:

```bash
export OPENAI_API_KEY=sk-...
dotnet run --project src/MiniHarness -- --live
```

Or with a local model through Ollama, no key and no bill:

```bash
export OPENAI_ENDPOINT=http://localhost:11434/v1
export HARNESS_MODEL=qwen3:8b
dotnet run --project src/MiniHarness -- --live
```

I ran the example three times with `qwen3:8b` on my laptop. All three times the model took the same route as the stand-in: file list, `src/BonusCalculator.cs`, answer. A real model doesn't have to do that, it could also have read the test or the tax file. The task is just very small.

The diagnosis was right all three times: `Math.Round` rounds to even by default. The cure was more interesting. Here's the end of the first answer:

```text
To fix this, the code would need to use `Math.Ceiling` or a custom rounding method
that always rounds .5 up.
```

One more run also recommended `Math.Ceiling`. Sounds convincing, but `Math.Ceiling` rounds everything up, so a customer paying 21 UAH would also get 3 points instead of 2. Now it's accounting's turn to suspect a conspiracy. The right answer is `MidpointRounding.AwayFromZero`.

The harness isn't to blame here: it brought the model the right file, and the model found the right line. But the advice on the fix is again a plausible continuation of text, and checking it is still your job. Good thing our agent can't edit files yet.

## What our assistant is missing

Next to Claude Code or Codex, our harness is a bike without pedals. It can't edit files or run commands, it doesn't ask for permission because there's nothing to ask about yet, it doesn't compact the history, and it knows nothing about `CLAUDE.md` or `AGENTS.md`. No skills or hooks either.

Each of these is a separate engineering problem, and each will get its own article. [The next one](/en/posts/harness-edits-and-permissions/){:target="_blank" rel="noopener"} adds editing, running commands and asking for permission. That's where it becomes clear why real agents have so many safety settings.

## Conclusion

The model writes requests, the harness carries them out. Everything an agent "can do" is really done by the program around the model: reading files, running commands, remembering the conversation, stopping in time. The model only decides what to ask for.

So when you pick an agent, don't look only at the model. Ask what tools it has, what it does without permission, and how it behaves when the history no longer fits in the context. A strong horse in a bad harness will get you as far as the nearest ditch.

And do give that coffee shop customer their third point. They've earned it.

## Sources and further reading

- [Claude Code: how the agentic loop works](https://code.claude.com/docs/en/how-claude-code-works){:target="_blank" rel="noopener"}
- [Anthropic: tool use, handling tool calls](https://platform.claude.com/docs/en/agents-and-tools/tool-use/handle-tool-calls){:target="_blank" rel="noopener"}
- [Anthropic: Effective harnesses for long-running agents](https://www.anthropic.com/engineering/effective-harnesses-for-long-running-agents){:target="_blank" rel="noopener"}
- [OpenAI: Unrolling the Codex agent loop](https://openai.com/index/unrolling-the-codex-agent-loop/){:target="_blank" rel="noopener"}
- [Microsoft Agent Framework: Agent Harness](https://learn.microsoft.com/en-us/agent-framework/concepts/harness){:target="_blank" rel="noopener"}
- [Microsoft.Extensions.AI: FunctionInvokingChatClient](https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai.functioninvokingchatclient){:target="_blank" rel="noopener"}
- [Runnable example: a minimal harness in C#](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/minimal-harness-dotnet){:target="_blank" rel="noopener"}
- [Backups Must Be Eaten with Sour Cream: what an LLM is](/en/posts/llm-for-developers/){:target="_blank" rel="noopener"}
- [Threat Modeling an AI Agent](/en/posts/ai-agent-threat-model/){:target="_blank" rel="noopener"}
