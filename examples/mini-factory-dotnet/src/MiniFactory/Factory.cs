namespace MiniFactory;

public enum Outcome
{
    ReadyForHuman,
    NeedsAnswer,
    Stuck,
}

public sealed record Result(string Issue, Outcome Outcome, int Repairs, string Note);

public sealed class Factory(string repo, string output, Agent agent)
{
    private const int MaxRepairs = 2;

    public async Task<Result> RunAsync(string issueFile)
    {
        var name = Path.GetFileNameWithoutExtension(issueFile);
        var issue = await File.ReadAllTextAsync(issueFile);

        var triage = await agent.TriageAsync(repo, issue);
        if (!triage.Ready)
        {
            return await ReportAsync(new(name, Outcome.NeedsAnswer, 0, triage.Question));
        }

        var folder = Path.Combine(output, "worktrees", name);
        await Shell.GitAsync(repo, "worktree", "add", "-q", "-b", name, folder);
        await agent.ImplementAsync(folder, issue, triage.Plan);
        if ((await Shell.GitAsync(folder, "status", "--porcelain")).Length == 0)
        {
            // "Nothing to do" is an answer. Do not send it back for repair: the agent will invent something.
            return await ReportAsync(new(name, Outcome.NeedsAnswer, 0, triage.Plan));
        }

        for (var repairs = 0; ; repairs++)
        {
            var problem = await FindProblemAsync(folder, issue);
            if (problem is null)
            {
                await Shell.GitAsync(folder, "commit", "-q", "-m", issue.Split('\n')[0].TrimStart('#', ' '));
                return await ReportAsync(new(name, Outcome.ReadyForHuman, repairs, triage.Plan));
            }

            if (repairs == MaxRepairs)
            {
                return await ReportAsync(new(name, Outcome.Stuck, repairs, problem));
            }

            await agent.FixAsync(folder, issue, problem);
        }
    }

    private async Task<string?> FindProblemAsync(string folder, string issue)
    {
        // Agent-written code runs here with your rights. See the README before you point this at real work.
        var tests = await Shell.RunAsync(folder, null, "dotnet", "test");
        if (tests.ExitCode != 0)
        {
            return $"The tests fail:\n{tests.Output}";
        }

        await Shell.GitAsync(folder, "add", "-A");
        var diff = await Shell.GitAsync(folder, "diff", "--cached");
        var review = await agent.ReviewAsync(folder, issue, diff);
        return review.Approved ? null : "The reviewer says:\n- " + string.Join("\n- ", review.Problems);
    }

    private async Task<Result> ReportAsync(Result result)
    {
        await File.WriteAllTextAsync(Path.Combine(output, "reports", $"{result.Issue}.md"),
            $"# {result.Issue}: {result.Outcome}\n\nRepairs: {result.Repairs}\n\n{result.Note}\n");
        return result;
    }
}
