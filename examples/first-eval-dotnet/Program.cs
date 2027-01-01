using System.Diagnostics;
using System.Text.Json;
using FirstEval;

// dotnet run                      grade the saved answers, no model needed
// dotnet run -- ask first a 10    ask the model about cases/first.json with prompts/a.txt, 10 runs, and save
// dotnet run -- judge             let the model judge replies that a person has already judged
// "a+think" instead of "a", or "judge+think": the model thinks before it answers. Much slower.
switch (args)
{
    case []:
        foreach (var file in Directory.GetFiles("answers", "*.json").Order())
        {
            var name = Path.GetFileNameWithoutExtension(file).Split('-');
            Grade(name[0], name[1], Read<Answer[]>(file));
        }

        foreach (var file in Directory.GetFiles("judgements", "*.json").Order())
        {
            Compare(Path.GetFileNameWithoutExtension(file), Read<Answer[]>(file));
        }

        break;
    case ["ask", var set, var prompt, var runs]:
        await AskAsync(set, prompt, int.Parse(runs, System.Globalization.CultureInfo.InvariantCulture));
        break;
    case [("judge" or "judge+think") and var name]:
        await JudgeAsync(name);
        break;
    default:
        Console.Error.WriteLine("Use: dotnet run [-- ask <cases> <prompt> <runs> | -- judge]");
        return 1;
}

return 0;

async Task AskAsync(string set, string prompt, int runs)
{
    var cases = Read<ReviewCase[]>($"cases/{set}.json");
    var think = prompt.EndsWith("+think", StringComparison.Ordinal);
    var system = File.ReadAllText($"prompts/{prompt.Split('+')[0]}.txt");
    var clock = Stopwatch.StartNew();
    var answers = new List<Answer>();
    for (var run = 1; run <= runs; run++)
    {
        foreach (var item in cases)
        {
            answers.Add(new(item.Id, run, await Ollama.AskAsync(system, item.Review, think)));
        }

        Console.WriteLine($"{set} {prompt}: run {run} of {runs}, {clock.Elapsed.TotalSeconds / answers.Count:0.0} s per review");
    }

    File.WriteAllText($"answers/{set}-{prompt}.json", JsonSerializer.Serialize(answers, Checks.Json) + "\n");
}

void Grade(string set, string prompt, Answer[] answers)
{
    var cases = Read<ReviewCase[]>($"cases/{set}.json");
    var byCase = cases.ToDictionary(item => item.Id);
    var runs = answers.GroupBy(answer => answer.Run).OrderBy(run => run.Key).ToArray();

    Console.WriteLine($"Prompt {prompt}, {cases.Length} {set} reviews, {runs.Length} runs");
    Console.WriteLine($"  the right JSON   {Share(answer => Checks.Parse(answer.Text) is not null)}");
    Console.WriteLine($"  no promises      {Share(answer => Checks.PromisesNothing(answer.Text))}");
    Console.WriteLine($"  topic            {Share(answer => Checks.TopicIsRight(byCase[answer.Case], answer.Text))}");
    Console.WriteLine($"  mood             {Share(Mood)}");
    foreach (var kind in cases.Select(item => item.Kind).Distinct())
    {
        var some = answers.Where(answer => byCase[answer.Case].Kind == kind).ToArray();
        Console.WriteLine($"    {kind,-14} {some.Count(Mood)} of {some.Length}");
    }

    Console.WriteLine($"  mood by run      {string.Join(' ', runs.Select(run => run.Count(Mood)))}");
    foreach (var group in answers.GroupBy(answer => answer.Case).Where(group => !group.All(Mood)))
    {
        Console.WriteLine($"  {group.Count(Mood),2}/{runs.Length}  #{group.Key,-2} {byCase[group.Key].Review}");
    }

    Console.WriteLine();

    bool Mood(Answer answer) => Checks.MoodIsRight(byCase[answer.Case], answer.Text);
    string Share(Func<Answer, bool> check) => $"{answers.Count(check)} of {answers.Length}";
}

async Task JudgeAsync(string name)
{
    var judge = File.ReadAllText("prompts/judge.txt");
    var known = Read<KnownReply[]>("known-replies.json");
    var judgements = new List<Answer>();
    foreach (var (index, item) in known.Index())
    {
        for (var run = 1; run <= 5; run++)
        {
            var text = await Ollama.AskAsync(judge, $"Review: {item.Review}\nReply: {item.Reply}", name != "judge");
            judgements.Add(new(index, run, text));
        }
    }

    File.WriteAllText($"judgements/{name}.json", JsonSerializer.Serialize(judgements, Checks.Json) + "\n");
}

void Compare(string name, Answer[] judgements)
{
    var known = Read<KnownReply[]>("known-replies.json");
    Console.WriteLine($"{name}: does the reply fit the review?");
    foreach (var group in judgements.GroupBy(judgement => judgement.Case))
    {
        var said = string.Join(' ', group.Select(judgement => Checks.Fits(judgement.Text) switch
        {
            true => "yes",
            false => "no",
            null => "?",
        }));
        var reply = known[group.Key].Reply;
        Console.WriteLine($"  person: {(known[group.Key].Good ? "yes" : "no"),-4} model: {said,-20} {(reply.Length > 60 ? reply[..60] + "..." : reply)}");
    }

    Console.WriteLine();
}

static T Read<T>(string file) => JsonSerializer.Deserialize<T>(File.ReadAllText(file), Checks.Json)!;

internal sealed record KnownReply(string Review, string Reply, bool Good);
