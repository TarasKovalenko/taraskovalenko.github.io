using System.ClientModel;
using Microsoft.Extensions.AI;
using MiniHarness;
using OpenAI;

var live = args.Contains("--live", StringComparer.Ordinal);
var workspace = args.SkipWhile(a => a != "--workspace").Skip(1).FirstOrDefault() ?? FindSampleWorkspace();

using IChatClient model = live ? CreateLiveClient() : new ScriptedModel();

var files = new WorkspaceTools(workspace);
AIFunction[] tools =
[
    AIFunctionFactory.Create(files.ListFiles, "list_files"),
    AIFunctionFactory.Create(files.ReadFile, "read_file"),
];

const string systemPrompt = """
    You help developers understand a code base.
    Use the tools to look at the code before you answer. You can only read files, not change them.
    Answer in plain text and name the file and line you are talking about.
    """;

const string task = """
    A customer paid 25 UAH and got 2 bonus points. They expected 3, because 2.5 should round up.
    Find where we round bonus points and explain why this happens.
    """;

Console.WriteLine(live ? "Model: live" : "Model: scripted (no API key needed)");
Console.WriteLine($"Workspace: {Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(workspace)))}");

if (args.Contains("--show-tools", StringComparer.Ordinal))
{
    foreach (var tool in tools)
    {
        Console.WriteLine($"{tool.Name}: {tool.Description}");
        Console.WriteLine(tool.JsonSchema);
    }

    Console.WriteLine();
}
Console.WriteLine();

var harness = new Harness(model, tools, maxSteps: 10, Console.Out);
var result = await harness.RunAsync(systemPrompt, task).ConfigureAwait(false);

Console.WriteLine();
Console.WriteLine(result.Answer);

static string FindSampleWorkspace()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
        var candidate = Path.Combine(dir.FullName, "sample-workspace");
        if (Directory.Exists(candidate))
        {
            return candidate;
        }
    }

    throw new DirectoryNotFoundException("sample-workspace not found. Pass --workspace <path>.");
}

static IChatClient CreateLiveClient()
{
    var endpoint = Environment.GetEnvironmentVariable("OPENAI_ENDPOINT");
    var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
        ?? (endpoint is null ? throw new InvalidOperationException("Set OPENAI_API_KEY, or OPENAI_ENDPOINT for a local model.") : "local");
    var modelId = Environment.GetEnvironmentVariable("HARNESS_MODEL") ?? "gpt-4.1-mini";

    var options = new OpenAIClientOptions();
    if (!string.IsNullOrWhiteSpace(endpoint))
    {
        options.Endpoint = new Uri(endpoint);
    }

    return new OpenAIClient(new ApiKeyCredential(apiKey), options)
        .GetChatClient(modelId)
        .AsIChatClient();
}
