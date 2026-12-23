using Microsoft.Extensions.AI;

namespace PermissionHarness;

/// <summary>
/// A stand-in for a real model, so the sample runs offline and the tests are deterministic.
/// The route is fixed: look, reproduce, edit, answer. If a call fails, it stops and says so.
/// </summary>
internal sealed class ScriptedModel : IChatClient
{
    private const string Bonus = "src/BonusCalculator.cs";

    private static readonly (string Tool, Dictionary<string, object?> Args)[] Script =
    [
        ("list_files", []),
        ("read_file", new() { ["path"] = Bonus }),
        ("run_command", new() { ["command"] = "dotnet test" }),
        ("edit_file", new()
        {
            ["path"] = Bonus,
            ["oldText"] = "return Math.Round(points);",
            ["newText"] = "return Math.Round(points, MidpointRounding.AwayFromZero);",
        }),
    ];

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var results = messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>()
            .Select(r => r.Result?.ToString() ?? string.Empty)
            .ToList();

        ChatMessage reply;
        if (results.LastOrDefault()?.StartsWith("Error:", StringComparison.Ordinal) == true)
        {
            reply = new(ChatRole.Assistant, $"I changed nothing. {Bonus} still needs MidpointRounding.AwayFromZero.");
        }
        else if (results.Count < Script.Length)
        {
            var (tool, args) = Script[results.Count];
            reply = new(ChatRole.Assistant, [new FunctionCallContent($"call_{results.Count + 1}", tool, args)]);
        }
        else
        {
            reply = new(ChatRole.Assistant, $"Fixed the rounding in {Bonus}: 2.5 now becomes 3.");
        }

        return Task.FromResult(new ChatResponse(reply) { ModelId = "scripted-model" });
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var response = await GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
        foreach (var update in response.ToChatResponseUpdates())
        {
            yield return update;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose()
    {
    }
}
