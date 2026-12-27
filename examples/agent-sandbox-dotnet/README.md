# A sandbox around `dotnet test`, in C# (.NET 10)

A runnable companion project for the article **Sand in the Pockets: A Sandbox for an AI Agent and What
Gets Out**.

- [`coffee-shop`](coffee-shop) has a curious test that tries to read and write the folder next door and
  go online, then writes down what worked in `curious.txt`
- [`neighbor`](neighbor) is that folder, with a decoy password
- [`src/SandboxRunner`](src/SandboxRunner) runs the tests with and without the macOS sandbox
- [`coffee-shop/.claude/settings.json`](coffee-shop/.claude/settings.json) has the same limits for Claude Code
- [`coffee-shop/.devcontainer/devcontainer.json`](coffee-shop/.devcontainer/devcontainer.json) puts the
  coffee shop and Claude Code in a container

## The runner (macOS only)

It uses `sandbox-exec` and needs the .NET 10 SDK or newer.

```bash
dotnet run --project src/SandboxRunner
```

Keep the repository outside the temporary folder: the sandbox may write there.

## Claude Code (macOS, Linux, WSL2)

Copy `coffee-shop` and `neighbor` out of this repository, keep them side by side, start `claude` in
`coffee-shop` and ask it to run the tests. It may ask you about `example.com`: say no. Then read
`curious.txt`.

## Dev container (needs Docker)

Open `coffee-shop` itself, not the whole repository, in an editor with dev container support and reopen it
in the container. Then run `dotnet test` there and read `curious.txt`: the neighbor is gone, the network is
still open. `workspaceMount` is what keeps the neighbor out. Without it, the tools mount the whole git
repository. Delete `bin` and `obj` when you switch between the container and your own machine.

The shop's `.claude/settings.json` turns on the Bash sandbox, and `bwrap` does not start in this container
as is. See the [Claude Code docs](https://code.claude.com/docs/en/sandbox-environments#custom-container) for
the nested setup, or start Claude Code with `claude --settings '{"sandbox":{"enabled":false}}'` and let the
container be the only boundary.

## Tests

```bash
dotnet test SandboxRunner.slnx
```

They start real commands in the real sandbox and are skipped on other systems.

## Known holes

The tests record two of them on purpose: a sandboxed command can reach any server on localhost, and a
build file written inside the project runs later, outside the sandbox, when you build. Check `git status` and delete `bin` and `obj` first. The profile
starts from "allow everything", so do not use it to run code you do not trust. Use a virtual
machine for that.
