# A small agent factory (.NET 10)

A runnable companion project for the article **The Barista Wants Cocoa: Building a Small Agent Factory in C#**.

It takes the tasks in [`issues`](issues) and leads each one to a branch that is ready for a person: triage and
plan, code in its own git worktree, tests, a review in a new session, up to two repairs. A person merges.

Nothing goes to GitHub. An issue is a file, a pull request is a local branch with a report.

```bash
dotnet run --project src/MiniFactory
```

You need the .NET 10 SDK or newer, git, and Claude Code signed in. The model calls cost money: with Claude
Haiku 5.5 one run took about two minutes and 7 to 9 cents. The results are in `.factory`: `reports`,
`worktrees` and the shop's own repository in `repo`.

## Before you point it at real work

- **The factory runs `dotnet test` on code an agent has just written, with your rights.** The agents have no
  Bash, but the tests they write can do anything you can. Run the factory in a container or a virtual machine.
- "Reported by" in an issue is only text here, and anybody can write it. In a real tracker take the author from
  the tracker, never from the text.

## The hidden check

[`src/Holdout`](src/Holdout) checks the results from outside. The agents never see it.

```bash
dotnet run --project src/Holdout -p:Shop=$PWD/.factory/worktrees/03-happy-hour -- 00 03
dotnet run --project src/Holdout -p:Shop=$PWD/merged -- 03 04 03+04
```

[`merged`](merged) is happy hour and the points limit merged together. Each branch was right, all the tests
pass, and `03+04` is wrong.
