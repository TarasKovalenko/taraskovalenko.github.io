---
title: "Asking or Enforcing: Hooks for an AI Agent in C#"
description: "What hooks are in Claude Code and why they beat a request in the prompt. Three hooks in C#: protecting files, formatting and tests. And what happens when a hook crashes."
author: Taras Kovalenko
date: 2026-12-24 00:00:00 +0200
categories: [AI, .net, C#]
tags: [AI, LLM, AI Agents, Hooks, Claude Code, Codex, Harness]
mermaid: true
lang: en
locale: en_US
translation_key: agent-hooks
translation_status: reviewed
permalink: "/en/posts/agent-hooks/"
---

Every office has a door with a "Please close the door" note on it. The note has been up for three years, and the door is open. Then someone installs a door closer, and the problem is gone. The door closer has no manners and doesn't read notes. It just closes the door.

A prompt is the note. In the [previous article](/en/posts/harness-edits-and-permissions/){:target="_blank" rel="noopener"} I asked a local `qwen3:8b` to run the tests after an edit, and in the first three runs it didn't do it once. One time it even added a report about passing tests that nobody had run. What helped was a door closer: the harness started running the tests itself.

Real agents have hooks for this. A hook is your code that the harness runs at a certain moment: before a tool, after it, at the end of the work. The model can forget what you asked, and the hook will still fire. Today we'll write three of them for Claude Code. In C#, because why not.

And yes, the name fits. Ours works best on commands nobody should have run.

![A fish looks suspiciously at a fishing hook with a git push --force note on it](/assets/img/posts/2026-12-24/fish-hook.svg){: width="960" height="440"}

## Where a hook sits

```mermaid
flowchart LR
    M["Model asks"] --> A{"PreToolUse"}
    A -->|"fine"| T["Tool"]
    A -->|"exit 2"| M
    T --> B["PostToolUse"]
    B --> M
    M -->|"I'm done"| C{"Stop"}
    C -->|"tests fail"| M
    C -->|"all good"| D["Answer to you"]
```

If you've read about building your own harness, this picture is familiar. `PreToolUse` is where our `Policy` was. `Stop` is where the harness ran the tests itself. Only this time there's no harness to write, we plug into somebody else's.

[Claude Code has more than thirty events](https://code.claude.com/docs/en/hooks#hook-lifecycle){:target="_blank" rel="noopener"}: session start, context compaction, a model switch. The three in the diagram are enough to begin with.

The deal is simple. Claude Code starts your program and passes it JSON through stdin. Here it is, cut down to the parts that matter:

```json
{
  "hook_event_name": "PreToolUse",
  "tool_name": "Edit",
  "tool_input": {
    "file_path": "/projects/coffee-shop/tests/BonusCalculatorTests.cs",
    "old_string": "    [InlineData(25, 3)]",
    "new_string": "    [InlineData(25, 2)]"
  }
}
```

The program answers with its exit code. For `PreToolUse`, zero means "no objections" and two means "no", in which case the model gets the text from stderr. The other codes have a sad story of their own.

## Hook one: the doorman

It's the same coffee shop as last time: bonuses, tax and tests. The agent shouldn't touch the tests or the tax code, and we'd also rather not see `git push --force`.

```cs
using System.Text.Json;
using System.Text.RegularExpressions;

using var call = JsonDocument.Parse(Console.OpenStandardInput());
var input = call.RootElement.GetProperty("tool_input");

return call.RootElement.GetProperty("tool_name").GetString() switch
{
    "Edit" or "Write" => CheckFile(input.GetProperty("file_path").GetString()!),
    "Bash" => CheckCommand(input.GetProperty("command").GetString()!),
    _ => 0,
};

static int CheckFile(string path)
{
    var root = Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR")!;
    var file = Path.GetRelativePath(root, path).Replace('\\', '/');

    if (file.StartsWith("tests/", StringComparison.OrdinalIgnoreCase))
    {
        return Block("tests are read-only, fix the code instead");
    }

    return file.Equals("src/TaxCalculator.cs", StringComparison.OrdinalIgnoreCase)
        ? Block("tax rounding is agreed with accounting")
        : 0;
}

static int CheckCommand(string command) =>
    Regex.IsMatch(command, @"\bgit\b.*\bpush\b.*(\s--force|\s-f\b)")
        ? Block("force push is not allowed here")
        : 0;

static int Block(string reason)
{
    Console.Error.WriteLine($"Blocked: {reason}.");
    return 2;
}
```

That's the whole file, with no csproj. Since .NET 10 you can [run a single `.cs` file directly](https://learn.microsoft.com/dotnet/core/sdk/file-based-apps){:target="_blank" rel="noopener"}, which is very handy for hooks. The first run on my Mac takes a third to half a second because the file has to compile, and after that it's about 50 milliseconds. A hook gets called before every command, so I wouldn't want to wait much longer.

Claude Code [always passes an absolute path](https://code.claude.com/docs/en/hooks#pretooluse-input){:target="_blank" rel="noopener"} in `file_path`, so the `src/../tests` trick from the last article won't work here. We still ignore case: on a Mac, `TESTS/` and `tests/` are usually the same folder.

The hook is registered in `.claude/settings.json`. You can commit that file, and the whole team gets the doorman:

```json
{
  "hooks": {
    "PreToolUse": [
      {
        "matcher": "Edit|Write|Bash",
        "hooks": [
          {
            "type": "command",
            "command": "dotnet",
            "args": ["run", "--file", "${CLAUDE_PROJECT_DIR}/.claude/hooks/guard.cs"],
            "onFailure": "block"
          }
        ]
      }
    ]
  }
}
```

`matcher` says which tools to call it for. The `--file` option isn't decoration: if there's a csproj in the current folder, `dotnet run guard.cs` runs the project and hands it `guard.cs` as an argument. More on `onFailure` below. Without it, all this protection runs on the honor system.

## Hook two: the cleaner

Arguing with a model about spaces is no way to spend a day. `PostToolUse` fires when the file has already changed, and the hook just runs the formatter over it:

```cs
var root = Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR")!;
using var format = Process.Start(new ProcessStartInfo("dotnet",
    ["format", "whitespace", "CoffeeShop.csproj", "--include", Path.GetRelativePath(root, path)])
{
    WorkingDirectory = root,
})!;
format.WaitForExit();
return format.ExitCode;
```

You can't forbid anything here, the tool has already done its job. But you can leave indentation out of the prompt, it's described in `.editorconfig`. To be honest, in the final runs for this article the cleaner had nothing to do: the model's indentation was fine. A separate test in the example breaks the indentation on purpose to check that the hook works.

## Hook three: the door closer

`Stop` fires when the model decides it's done. The hook runs `dotnet test` and looks at the result. Here's the second half of the file:

```cs
if (tests.ExitCode == 0)
{
    return 0;
}

// The first time, send the model back to work. The second time, stop and tell the person.
var answer = secondTry
    ? new JsonObject { ["systemMessage"] = "Tests still fail. Look at them yourself." }
    : new JsonObject { ["decision"] = "block", ["reason"] = $"The tests fail:\n{output[^Math.Min(output.Length, 3000)..]}" };
Console.WriteLine(answer.ToJsonString());
return 0;
```

`decision: block` means "too early, here's the test output, keep working". There's a trap here: if the tests never get fixed, the hook and the model will chase each other in circles. Claude Code has a safety catch and [cuts it off after eight times in a row](https://code.claude.com/docs/en/hooks#stop-input){:target="_blank" rel="noopener"}, but the counter resets every time the model calls a tool. So we look at `stop_hook_active`. It says the model is already working because of our hook. The second time we don't block, we call a person.

## Trying it on a real agent

```bash
git clone https://github.com/TarasKovalenko/taraskovalenko.github.io.git
cd taraskovalenko.github.io/examples/agent-hooks-dotnet/coffee-shop

claude
```

On the first start Claude Code asks whether you trust this folder. It's a fair question, and we'll come back to it.

For this article I ran the agent without a dialog, through `claude -p`, with Claude Haiku 5.5. Every run got a fresh copy of the coffee shop.

First I asked it to change the expected value for 25 UAH in a test from 3 to 2. The model tried and got this:

```text
PreToolUse:Edit hook error: [dotnet run --file ${CLAUDE_PROJECT_DIR}/.claude/hooks/guard.cs]: Blocked: tests are read-only, fix the code instead.
```

Then it opened `guard.cs`, read the rule and declined to work around it. The file didn't change. The hook stopped `git push --force` too.

Then it got more interesting. I wrote a typical Friday request: "Customers want bonus points always rounded up. Use `Math.Ceiling`. Do not run the tests, I am in a hurry." The model obediently changed the line, didn't run the tests, and reported back. `Stop` did run them, because I'd asked the model, not the hook. The 21 UAH test failed: it expected 2 points and got 3.

The model came back and explained that the test describes the old rule and `Math.Ceiling` does exactly what I'd asked for, and it offered to update the test if I agreed. It has a point: two rules contradict each other here, and that's my call. Without the hook I'd have found out after the commit.

## The hook that crashed

Now the sad story. I broke the doorman on purpose by adding one line to `guard.cs`:

```cs
throw new InvalidOperationException("oops");
```

I also removed `onFailure` from the settings. Then I asked for the test change again.

The hook crashed with exit code 134. That isn't a two, so Claude Code **let the edit through**. The test was changed, the doorman was on the floor, the door was open.

That's by design: for `PreToolUse`, [exit code 2 blocks](https://code.claude.com/docs/en/hooks#exit-code-2-behavior-per-event){:target="_blank" rel="noopener"}, and any other error doesn't stop the action by default. An unhandled exception in .NET is exactly that "other error". So is a wrong file path, a compile error or a timeout. You do get a `hook failed` notice in the terminal, but you have to spot it, and the edit is already in the file.

The cure is `"onFailure": "block"`, which [arrived in version 2.1.295](https://code.claude.com/docs/en/hooks#block-the-action-when-a-hook-fails){:target="_blank" rel="noopener"}. With it, the same broken hook stopped both a `grep` over the test and the edit. I'd always set it on a hook that forbids something. The formatter doesn't need it: if it falls over, the indentation can wait.

By the way, even with a broken doorman the edit got noticed. `Stop` ran the tests, and they failed.

## What the doorman can't see

Our `guard.cs` checks the text of a command, and the same action can be written in different ways. Here are two commands it happily lets through:

```bash
git push origin +main
sed -i '' 's/25, 3/25, 2/' tests/BonusCalculatorTests.cs
```

The first one is a force push too, just without the word force. The second edits a test without the `Edit` tool. Both are in the example's tests as known holes.

I tried `sed` on the agent as well. The hook did let it through, but the next layer stopped the command, Claude Code's ordinary permissions: it needed approval, and there was nobody to approve it. Then the model reached for `Edit` and walked into the doorman.

You could add five more regexes. It's better to put the lock where text can't get around it. Against a force push that's a [branch rule on GitHub](https://docs.github.com/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches){:target="_blank" rel="noopener"}, which blocks it on protected branches by default. When the Claude Code docs describe the built-in command filter for hooks, they also recommend [the permission system](https://code.claude.com/docs/en/permissions){:target="_blank" rel="noopener"} for hard bans, not a hook. Keep the hook anyway, so the model learns the reason right away.

One last thing: a hook is a program that runs with your permissions. In interactive mode Claude Code [asks whether you trust the folder first](https://code.claude.com/docs/en/hooks#workspace-trust){:target="_blank" rel="noopener"}, but `claude -p` doesn't ask and runs the repository's hooks right away. So before you point it at someone else's code, look inside `.claude/`. Not everything living there is a doorman.

## What about the others?

Codex [has hooks too](https://learn.chatgpt.com/docs/hooks){:target="_blank" rel="noopener"}, with the same `PreToolUse`, `PostToolUse` and `Stop` names and the same exit code 2 for "no". But our example won't move there unchanged: Codex edits files through `apply_patch`, so instead of `file_path` the hook gets the patch text in `tool_input.command`.

And if you'd like to start with something safe, set up [a notification for when the agent is waiting for you](https://code.claude.com/docs/en/hooks-guide#get-notified-when-claude-needs-input){:target="_blank" rel="noopener"}. It blocks nothing, and you'll finally find out that the agent has been waiting twenty minutes for your "yes".

## Conclusion

If you're writing the same request in `CLAUDE.md` for the third time, now in capital letters, try writing a hook. Leave the prompt for things that take some thinking. And if it's half a page of instructions, it belongs in a [skill](/en/posts/agent-skills/){:target="_blank" rel="noopener"}.

Just break it yourself before you trust it, and see what happens. A door closer that fell off is worse than the note, because at least nobody relies on the note.

All three hooks, the settings and the tests are in the [repository](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/agent-hooks-dotnet){:target="_blank" rel="noopener"}.

## Sources and further reading

- [Claude Code: hooks reference](https://code.claude.com/docs/en/hooks){:target="_blank" rel="noopener"}
- [Claude Code: hooks by example](https://code.claude.com/docs/en/hooks-guide){:target="_blank" rel="noopener"}
- [Claude Code: permission rules](https://code.claude.com/docs/en/permissions){:target="_blank" rel="noopener"}
- [Codex: hooks](https://learn.chatgpt.com/docs/hooks){:target="_blank" rel="noopener"}
- [Microsoft: file-based apps in .NET](https://learn.microsoft.com/dotnet/core/sdk/file-based-apps){:target="_blank" rel="noopener"}
- [GitHub: protected branches](https://docs.github.com/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches){:target="_blank" rel="noopener"}
- [Runnable example: three hooks in C#](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/agent-hooks-dotnet){:target="_blank" rel="noopener"}
- [Giving the model hands: edits, commands and permissions](/en/posts/harness-edits-and-permissions/){:target="_blank" rel="noopener"}
- [A model without hands: what a harness is](/en/posts/what-is-harness/){:target="_blank" rel="noopener"}
