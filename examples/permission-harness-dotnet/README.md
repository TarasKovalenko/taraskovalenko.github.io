# An agent harness that edits, runs commands and asks first (.NET 10)

A runnable companion project for the article **Giving the model hands: edits, commands and
permissions in your own C# harness**. It continues
[`minimal-harness-dotnet`](../minimal-harness-dotnet), which could only read.

What is new:

- `edit_file` replaces one exact piece of text that must occur once in the file
- `run_command` starts one process without a shell, with a timeout, capped output and a short
  list of environment variables, so API keys are not passed on
- [`Policy.cs`](src/PermissionHarness/Policy.cs) decides before every tool call: allow, ask or deny
- after an edit the harness runs `dotnet test` itself instead of trusting the model's report

## Running it

No API key needed. The default run uses a scripted stand-in for the model and asks you to
approve one edit:

```bash
dotnet run --project src/PermissionHarness
dotnet test PermissionHarness.slnx
```

With a local model through Ollama, no key needed:

```bash
ollama pull qwen3:8b
dotnet run --project src/PermissionHarness -- --ollama
dotnet run --project src/PermissionHarness -- --ollama <model>   # any other model with tool support
```

For a hosted OpenAI-compatible API set `OPENAI_API_KEY` and run with `--live`. `OPENAI_ENDPOINT` and
`HARNESS_MODEL` are optional.

Every run copies `sample-workspace` to a new temp folder and works there. The sample itself has
one failing test on purpose. The copy is not deleted, so you can look at the result.

## This is not a sandbox

`dotnet test` runs whatever code is in the project, and the agent can edit that code. The policy
controls which edits and commands happen. It does not limit what a started process can do: it can
read your files and use the network. The path check does not resolve symbolic links either. Do not
point this at code you do not trust. Use a container or a virtual machine for that.

## What the tests cover

- edits to tests, tax code and project files are denied without asking, also through `src/../tests`
- only `dotnet build` and `dotnet test` run, exactly as written
- an edit happens only after a yes
- an edit with missing or repeated old text changes nothing
- the harness checks every edit itself and reports the result
- a path outside the workspace is refused
- a command does not see `OPENAI_API_KEY`, and a slow one is stopped
