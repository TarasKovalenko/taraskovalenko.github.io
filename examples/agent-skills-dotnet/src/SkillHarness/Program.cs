using System.ClientModel;
using Microsoft.Extensions.AI;
using OpenAI;
using SkillHarness;

var root = FindExample();
var skills = new SkillCatalog(Path.Combine(root, "coffee-shop", ".claude", "skills"));

var systemPrompt = $"""
    You help developers of a small coffee shop project.
    You have skills. Load one when the task matches its description:
    {skills.Listing()}
    """;

if (!args.Contains("--ollama", StringComparer.Ordinal))
{
    var body = skills.LoadSkill("review-change");
    var rules = skills.ReadSkillFile("review-change", "money-rules.md");
    Console.WriteLine($"Always in the prompt:  {skills.Listing().Length,5} chars");
    Console.WriteLine($"Loaded on request:     {body.Length,5} chars, SKILL.md");
    Console.WriteLine($"Loaded if needed:      {rules.Length,5} chars, money-rules.md");
    Console.WriteLine();
    Console.WriteLine(systemPrompt);
    return;
}

if (!await OllamaIsRunningAsync().ConfigureAwait(false))
{
    Console.Error.WriteLine("Ollama does not answer on http://localhost:11434. Start it and try again.");
    Environment.ExitCode = 1;
    return;
}

// "--ollama" uses qwen3:8b, "--ollama <model>" any other model that supports tools.
var next = args.SkipWhile(a => a != "--ollama").Skip(1).FirstOrDefault();
var modelId = next is null || next.StartsWith('-') ? "qwen3:8b" : next;

// With "--by-hand" the person picks the skill, the way "/review-change" does in Claude Code.
var request = "Review my change. Is it ready to merge?";
if (args.Contains("--by-hand", StringComparer.Ordinal))
{
    request = $"Follow the review-change skill:\n\n{skills.LoadSkill("review-change")}\n\n{request}";
}

using var client = new OpenAIClient(new ApiKeyCredential("local"), new OpenAIClientOptions { Endpoint = new Uri("http://localhost:11434/v1") })
    .GetChatClient(modelId)
    .AsIChatClient()
    .AsBuilder()
    .UseFunctionInvocation(configure: c => c.FunctionInvoker = (context, ct) =>
    {
        Console.WriteLine($"-> {context.Function.Name}({string.Join(", ", context.Arguments.Values)})");
        return context.Function.InvokeAsync(context.Arguments, ct);
    })
    .Build();

var response = await client.GetResponseAsync(
    [new(ChatRole.System, systemPrompt), new(ChatRole.User, request)],
    new ChatOptions
    {
        Tools =
        [
            AIFunctionFactory.Create(skills.LoadSkill, "load_skill"),
            AIFunctionFactory.Create(skills.ReadSkillFile, "read_skill_file"),
            AIFunctionFactory.Create(() => File.ReadAllText(Path.Combine(root, "change.patch")), "get_diff", "Returns the change to review as a diff."),
        ],
    }).ConfigureAwait(false);

Console.WriteLine();
Console.WriteLine(response.Text);

static async Task<bool> OllamaIsRunningAsync()
{
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
    try
    {
        using var reply = await http.GetAsync(new Uri("http://localhost:11434/api/version")).ConfigureAwait(false);
        return reply.IsSuccessStatusCode;
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
        return false;
    }
}

static string FindExample()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
        if (File.Exists(Path.Combine(dir.FullName, "change.patch")))
        {
            return dir.FullName;
        }
    }

    throw new DirectoryNotFoundException("Run it from the repository.");
}
