using Microsoft.Extensions.AI;

namespace MiniHarness;

internal sealed record HarnessResult(string Answer, int Steps, bool StoppedByLimit);

/// <summary>
/// The whole agent loop: send the history to the model, run the tools it asks for,
/// put the results back into the history, repeat until it answers with plain text.
/// </summary>
internal sealed class Harness(IChatClient model, IReadOnlyList<AIFunction> tools, int maxSteps, TextWriter log)
{
    public async Task<HarnessResult> RunAsync(string systemPrompt, string task, CancellationToken ct = default)
    {
        List<ChatMessage> history =
        [
            new(ChatRole.System, systemPrompt),
            new(ChatRole.User, task),
        ];
        var options = new ChatOptions { Tools = [.. tools] };

        for (var step = 1; step <= maxSteps; step++)
        {
            await log.WriteLineAsync($"step {step} -> model: {history.Count} messages, {Size(history)} chars, {tools.Count} tools").ConfigureAwait(false);

            var response = await model.GetResponseAsync(history, options, ct).ConfigureAwait(false);
            history.AddRange(response.Messages);

            var calls = response.Messages
                .SelectMany(m => m.Contents)
                .OfType<FunctionCallContent>()
                .ToList();

            if (calls.Count == 0)
            {
                await log.WriteLineAsync("       <- model answers, no tool calls").ConfigureAwait(false);
                return new HarnessResult(response.Text, step, StoppedByLimit: false);
            }

            foreach (var call in calls)
            {
                await log.WriteLineAsync($"       <- model asks: {Describe(call)}").ConfigureAwait(false);
                var result = await RunToolAsync(call, ct).ConfigureAwait(false);
                await log.WriteLineAsync($"       harness ran it: {Summary(result)}").ConfigureAwait(false);
                history.Add(new ChatMessage(ChatRole.Tool, [new FunctionResultContent(call.CallId, result)]));
            }
        }

        return new HarnessResult($"Stopped after {maxSteps} steps without an answer.", maxSteps, StoppedByLimit: true);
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
            var result = await tool.InvokeAsync(new AIFunctionArguments(call.Arguments), ct).ConfigureAwait(false);
            return result?.ToString() ?? string.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Errors go back to the model as text, so it can try something else.
            return $"Error: {ex.Message}";
        }
    }

    private static int Size(List<ChatMessage> history) =>
        history.Sum(m => m.Contents.Sum(c => c switch
        {
            TextContent t => t.Text.Length,
            FunctionResultContent r => r.Result?.ToString()?.Length ?? 0,
            FunctionCallContent f => f.Name.Length + (f.Arguments?.Sum(a => a.Key.Length + (a.Value?.ToString()?.Length ?? 0)) ?? 0),
            _ => 0,
        }));

    private static string Describe(FunctionCallContent call) =>
        $"{call.Name}({string.Join(", ", call.Arguments?.Select(a => $"{a.Key}: {a.Value}") ?? [])})";

    private static string Summary(string result)
    {
        var lines = result.Split('\n');
        return result.StartsWith("Error:", StringComparison.Ordinal) ? result : $"{lines.Length} lines back";
    }
}
