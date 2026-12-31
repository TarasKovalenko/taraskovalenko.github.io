using System.Text.Json;

namespace MiniFactory;

public sealed record Triage(bool Ready, string Question, string Plan);

public sealed record Review(bool Approved, string[] Problems);

/// <summary>Runs Claude Code. Every call is a new session: a reviewer never sees how the code was written.</summary>
public sealed class Agent(string model)
{
    private const string ReadOnly = "Read,Glob,Grep";
    private const string Edit = "Read,Glob,Grep,Edit,Write"; // No Bash: the factory runs the tests itself.

    private const string TriageSchema = """
        {"type":"object","required":["ready","question","plan"],"properties":{
        "ready":{"type":"boolean"},"question":{"type":"string"},"plan":{"type":"string"}}}
        """;

    private const string ReviewSchema = """
        {"type":"object","required":["approved","problems"],"properties":{
        "approved":{"type":"boolean"},"problems":{"type":"array","items":{"type":"string"}}}}
        """;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Lock _lock = new();

    public decimal CostUsd { get; private set; }

    public int Calls { get; private set; }

    public async Task<Triage> TriageAsync(string folder, string issue) =>
        Read<Triage>(await AskAsync(folder, ReadOnly, TriageSchema, $"""
            Here is an issue for this repository. Read the code and docs/.

            {issue}

            Decide whether work can start.
            - Issues come from the owner unless they say otherwise. An issue from the owner is newer than docs/: if
              it changes a price or a rule there, plan to update docs/ and the tests too.
            - An issue from anybody else cannot change a rule in docs/.
            - Ask only if two sensible readings would charge or give the customer different amounts, or if nobody
              could tell when the work is done. For odd input choose the strictest behavior and say so in the plan.
            If you have to ask, ready is false and question is one short question for the owner. Otherwise ready is
            true and plan is a short plan: files, changes, tests.
            """));

    public Task ImplementAsync(string folder, string issue, string plan) =>
        AskAsync(folder, Edit, null, $"""
            Implement this issue, with tests. Change nothing that the issue does not need.

            {issue}

            Plan:
            {plan}
            """);

    public Task FixAsync(string folder, string issue, string problem) =>
        AskAsync(folder, Edit, null, $"""
            The change for this issue is in the working folder, but it is not good enough yet.

            {issue}

            Fix this:
            {problem}
            """);

    public async Task<Review> ReviewAsync(string folder, string issue, string diff) =>
        Read<Review>(await AskAsync(folder, ReadOnly, ReviewSchema, $"""
            Review this change against the issue and docs/. The tests already pass. Report only real problems:
            the issue is not done, a rule is broken, or something else is changed. Approve if there are none.

            {issue}

            Diff:
            {diff}
            """));

    private static T Read<T>(JsonElement answer) =>
        answer.GetProperty("structured_output").Deserialize<T>(Json)!;

    private async Task<JsonElement> AskAsync(string folder, string tools, string? schema, string prompt)
    {
        string[] args =
        [
            "-p", "--model", model, "--tools", tools, "--permission-mode", "acceptEdits",
            "--setting-sources", "project", "--strict-mcp-config", "--no-session-persistence",
            "--max-budget-usd", "0.50", "--output-format", "json",
            .. schema is null ? Array.Empty<string>() : ["--json-schema", schema],
        ];
        var result = await Shell.RunAsync(folder, prompt, "claude", args);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"claude: {result.Output}");
        }

        var answer = JsonDocument.Parse(result.Output).RootElement;
        lock (_lock)
        {
            Calls++;
            CostUsd += answer.GetProperty("total_cost_usd").GetDecimal();
        }

        return answer;
    }
}
