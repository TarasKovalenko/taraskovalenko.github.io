# A review skill and a harness that loads it, in C# (.NET 10)

A runnable companion project for the article **A Box Labeled Misc: Skills for an AI Agent and Why It
Misses Them**.

- [`coffee-shop`](coffee-shop) is a small project with a Claude Code skill in
  [`.claude/skills/review-change`](coffee-shop/.claude/skills/review-change)
- [`change.patch`](change.patch) is a change with a few problems for the skill to find
- [`src/SkillHarness`](src/SkillHarness) shows how a harness lists skills and loads them on request

You need the .NET 10 SDK or newer.

## The harness

```bash
dotnet run --project src/SkillHarness                          # no model: what goes into the context and when
dotnet run --project src/SkillHarness -- --ollama              # qwen3:8b decides whether to load the skill
dotnet run --project src/SkillHarness -- --ollama --by-hand    # the harness puts the skill into the request
```

`--ollama <model>` uses another local model that supports tools.

## The skill in Claude Code

Copy `coffee-shop` out of this repository first, so that the agent sees only the shop:

```bash
cp -R coffee-shop /tmp/coffee-shop && cp change.patch /tmp && cd /tmp/coffee-shop
git init && git add . && git commit -m "init" && git apply ../change.patch
claude
```

Ask `Can I commit this?`, or type `/review-change`. Then change the description to `Helps with code.`,
start a new session and ask again.

## Tests

```bash
dotnet test SkillHarness.slnx
```
