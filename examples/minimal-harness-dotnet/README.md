# A minimal agent harness in C# (.NET 10)

A runnable companion project for the article **Model without hands: what a harness is and how
to build one in C#**. The whole agent is one loop in [`Harness.cs`](src/MiniHarness/Harness.cs):
send the history to the model, run the tools it asks for, add the results to the history, and
repeat until it answers with plain text.

It has two read-only tools, `list_files` and `read_file`, both limited to one folder. The task
is a small coffee shop project in [`sample-workspace`](sample-workspace): a customer paid 25 UAH
and got 2 bonus points instead of 3, and the agent has to find out why.

It targets .NET 10 and `Microsoft.Extensions.AI` 10.11.0.

## Running it

No API key needed. The default run uses a scripted stand-in for the model:

```bash
dotnet run --project src/MiniHarness
dotnet run --project src/MiniHarness -- --show-tools   # print the tool schemas
dotnet test MinimalHarness.slnx
```

With any OpenAI-compatible API:

```bash
export OPENAI_API_KEY=sk-...
export HARNESS_MODEL=gpt-4.1-mini        # optional
dotnet run --project src/MiniHarness -- --live
```

With a local model through Ollama, no key needed:

```bash
ollama pull qwen3:8b
export OPENAI_ENDPOINT=http://localhost:11434/v1
export HARNESS_MODEL=qwen3:8b
dotnet run --project src/MiniHarness -- --live
```

Point it at your own project with `--workspace <path>`. It can only read files there.

## What the scripted model is and is not

`ScriptedModel` always does the same three things: list the files, read the one about bonuses,
answer. It reproduces the shape of a tool-calling conversation exactly. It does not reproduce a
model's judgment. Everything about the loop, the step limit, the path check and error handling is
real code you can step through. Nothing here measures answer quality.

## What the tests cover

- the scripted run finishes in three steps and names the right file and line
- the loop stops at `maxSteps` when the model never answers
- a path outside the workspace comes back to the model as an error
- an unknown tool comes back as an error instead of crashing
- `list_files` returns relative paths

## What a real harness adds

Editing files, running commands, asking for permission, compacting a long history, project
instructions such as `CLAUDE.md` or `AGENTS.md`, skills and hooks. Each of these is a separate
article in the series.
