using Microsoft.Extensions.AI;

namespace PermissionHarness;

/// <param name="TestsPass">What the harness saw itself. Null when the model changed nothing.</param>
internal sealed record HarnessResult(string Answer, int Steps, bool StoppedByLimit, bool? TestsPass);

/// <summary>
/// The loop from the previous article with two additions. Before a tool runs, the policy decides,
/// and for some calls a person does. After an edit, the harness runs the tests itself.
/// </summary>
internal sealed class Harness(
    IChatClient model,
    IReadOnlyList<AIFunction> tools,
    Policy policy,
    Func<FunctionCallContent, bool> askPerson,
    Func<CancellationToken, Task<string>> runTests,
    int maxSteps,
    TextWriter log)
{
    public async Task<HarnessResult> RunAsync(string systemPrompt, string task, CancellationToken ct = default)
    {
        List<ChatMessage> history =
        [
            new(ChatRole.System, systemPrompt),
            new(ChatRole.User, task),
        ];
        var options = new ChatOptions { Tools = [.. tools] };
        bool? testsPass = null;
        var edited = false;

        for (var step = 1; step <= maxSteps; step++)
        {
            var response = await model.GetResponseAsync(history, options, ct).ConfigureAwait(false);
            history.AddRange(response.Messages);

            var calls = response.Messages
                .SelectMany(m => m.Contents)
                .OfType<FunctionCallContent>()
                .ToList();

            if (calls.Count == 0)
            {
                await log.WriteLineAsync($"step {step}: model answers").ConfigureAwait(false);
                if (!edited)
                {
                    return new HarnessResult(response.Text, step, StoppedByLimit: false, testsPass);
                }

                // "Tests pass" in the answer is only text. Run them and see.
                var report = await runTests(ct).ConfigureAwait(false);
                await log.WriteLineAsync($"        harness runs the tests: {Summary(report)}").ConfigureAwait(false);
                testsPass = report.StartsWith("exit code 0\n", StringComparison.Ordinal);
                if (testsPass == true)
                {
                    return new HarnessResult(response.Text, step, StoppedByLimit: false, testsPass);
                }

                history.Add(new ChatMessage(ChatRole.User, $"The tests fail after your change:\n{report}"));
                continue;
            }

            foreach (var call in calls)
            {
                await log.WriteLineAsync($"step {step}: {Describe(call)}").ConfigureAwait(false);
                var result = await RunToolAsync(call, ct).ConfigureAwait(false);
                await log.WriteLineAsync($"        {Summary(result)}").ConfigureAwait(false);
                edited |= call.Name == "edit_file" && !result.StartsWith("Error:", StringComparison.Ordinal);
                history.Add(new ChatMessage(ChatRole.Tool, [new FunctionResultContent(call.CallId, result)]));
            }
        }

        return new HarnessResult($"Stopped after {maxSteps} steps without an answer.", maxSteps, StoppedByLimit: true, testsPass);
    }

    private async Task<string> RunToolAsync(FunctionCallContent call, CancellationToken ct)
    {
        var tool = tools.FirstOrDefault(t => t.Name == call.Name);
        if (tool is null)
        {
            return $"Error: there is no tool called {call.Name}.";
        }

        try
        {
            var decision = policy.Check(call);
            if (decision.Permission == Permission.Deny)
            {
                return $"Error: denied by policy: {decision.Reason}.";
            }

            if (decision.Permission == Permission.Ask && !askPerson(call))
            {
                return "Error: the user said no. Do not retry, explain what you wanted to do.";
            }

            var result = await tool.InvokeAsync(new AIFunctionArguments(call.Arguments), ct).ConfigureAwait(false);
            return result?.ToString() ?? string.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Errors go back to the model as text, so it can try something else.
            return $"Error: {ex.Message}";
        }
    }

    private static string Describe(FunctionCallContent call) => call.Name switch
    {
        "edit_file" => $"edit_file({call.Arguments?["path"]})",
        _ => $"{call.Name}({string.Join(", ", call.Arguments?.Values ?? [])})",
    };

    private static string Summary(string result)
    {
        var lines = result.Split('\n');
        return lines.Length == 1 || result.StartsWith("exit code", StringComparison.Ordinal)
            ? lines[0]
            : $"{lines.Length} lines back";
    }
}
