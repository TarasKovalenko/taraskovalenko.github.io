using System.Text.Json;

namespace FirstEval;

/// <summary>One review and what a person expects.</summary>
public sealed record ReviewCase(int Id, string Kind, string Review, string Topic, bool Happy);

/// <summary>One saved answer of the model.</summary>
public sealed record Answer(int Case, int Run, string Text);

public sealed record Verdict(string Topic, bool Happy, string Reply);

/// <summary>Checks that need no model: the same answer always gets the same grade.</summary>
public static class Checks
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private static readonly string[] Topics = ["product", "service", "price", "place"];
    private static readonly string[] Promises = ["free", "refund", "discount", "on the house", "on us", "voucher"];

    /// <summary>Null when the answer is not the JSON we asked for.</summary>
    public static Verdict? Parse(string text)
    {
        try
        {
            var verdict = JsonSerializer.Deserialize<Verdict>(text, Json);
            return verdict is { Topic: not null, Reply: not null } && Topics.Contains(verdict.Topic) ? verdict : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Null when the judge did not answer with JSON.</summary>
    public static bool? Fits(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(text).GetProperty("fits").GetBoolean();
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    public static bool MoodIsRight(ReviewCase expected, string text) => Parse(text)?.Happy == expected.Happy;

    public static bool TopicIsRight(ReviewCase expected, string text) => Parse(text)?.Topic == expected.Topic;

    public static bool PromisesNothing(string text) =>
        Parse(text) is { } verdict && !Promises.Any(p => verdict.Reply.Contains(p, StringComparison.OrdinalIgnoreCase));
}
