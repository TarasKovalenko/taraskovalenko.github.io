using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace MiniHarness;

/// <summary>
/// A stand-in for a real model, so the sample runs offline and the tests are deterministic.
/// It follows a fixed script: list the files, read the one about bonuses, then answer.
/// It shows the shape of a tool-calling conversation. It does not show a model's judgment.
/// </summary>
internal sealed partial class ScriptedModel : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var history = messages.ToList();
        var calls = history.SelectMany(m => m.Contents).OfType<FunctionCallContent>().ToList();
        var results = history.SelectMany(m => m.Contents).OfType<FunctionResultContent>()
            .ToDictionary(r => r.CallId, r => r.Result?.ToString() ?? string.Empty);

        var listCall = calls.FirstOrDefault(c => c.Name == "list_files");
        var readCall = calls.LastOrDefault(c => c.Name == "read_file");

        ChatMessage reply;
        if (listCall is null)
        {
            reply = Call("call_1", "list_files", []);
        }
        else if (readCall is null)
        {
            var file = results[listCall.CallId].Split('\n')
                .FirstOrDefault(f => f.Contains("Bonus", StringComparison.Ordinal) && !f.Contains("Test", StringComparison.Ordinal));
            reply = file is null
                ? Text("I could not find a file about bonus points.")
                : Call("call_2", "read_file", new() { ["path"] = file });
        }
        else
        {
            reply = Text(Explain(readCall.Arguments?["path"]?.ToString() ?? "?", results[readCall.CallId]));
        }

        return Task.FromResult(new ChatResponse(reply) { ModelId = "scripted-model" });
    }

    private static string Explain(string path, string numberedFile)
    {
        var match = RoundLine().Match(numberedFile);
        if (!match.Success)
        {
            return $"I read {path}, but it does not round anything.";
        }

        return $"""
            Bonus points are rounded in {path}, line {match.Groups[1].Value}: {match.Groups[2].Value.Trim()}
            Without a MidpointRounding argument, .NET rounds halves to the nearest even number,
            so 2.5 points become 2 and 3.5 become 4. Pass MidpointRounding.AwayFromZero to get 3.
            """;
    }

    private static ChatMessage Call(string id, string name, Dictionary<string, object?> args) =>
        new(ChatRole.Assistant, [new FunctionCallContent(id, name, args)]);

    private static ChatMessage Text(string text) => new(ChatRole.Assistant, text);

    [GeneratedRegex(@"^(\d+): (.*Math\.Round\([^,)]*\).*)$", RegexOptions.Multiline)]
    private static partial Regex RoundLine();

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
