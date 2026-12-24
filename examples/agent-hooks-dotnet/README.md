# Three hooks for an AI agent in C# (.NET 10)

A runnable companion project for the article **Asking or Enforcing: Hooks for an AI Agent in C#**.
[`coffee-shop`](coffee-shop) is a small project with Claude Code hooks in
[`.claude`](coffee-shop/.claude):

- `guard.cs` (`PreToolUse`) blocks edits to tests and tax code, and the usual spellings of a force push
- `format.cs` (`PostToolUse`) runs `dotnet format whitespace` on the changed file
- `run-tests.cs` (`Stop`) runs the tests when the model says it is done, and sends it back once if they fail

Each hook is a single file, started with `dotnet run --file`. You need the .NET 10 SDK or newer, and
Claude Code 2.1.295 or newer for `onFailure`.

## Running it

Copy `coffee-shop` out of this repository first if you do not want the agent to change it here.

```bash
cd coffee-shop
claude
```

Ask it to change a test, or to use `Math.Ceiling` in `src/BonusCalculator.cs` without running the tests.

You can also try a hook without an agent:

```bash
cd coffee-shop
export CLAUDE_PROJECT_DIR=$PWD
echo '{"tool_name":"Bash","tool_input":{"command":"git push --force"}}' | dotnet run --file .claude/hooks/guard.cs
echo $?   # 2
```

## Tests

The tests start the real hook files the way Claude Code does: JSON on stdin, exit code and output back.

```bash
dotnet test tests/AgentHooks.Tests
```

They take about half a minute, because each test works on its own copy of the shop.

## Known holes

`guard.cs` looks at the text of a command. `git push origin +main` and `sed -i` on a test file get past
it, and the tests record that on purpose. Use branch protection and permission rules for hard limits.
Hooks run with your user permissions, so read the ones in a repository before you trust it.
