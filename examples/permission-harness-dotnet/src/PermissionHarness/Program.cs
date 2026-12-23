using System.ClientModel;
using Microsoft.Extensions.AI;
using OpenAI;
using PermissionHarness;

var ollama = args.Contains("--ollama", StringComparer.Ordinal);
var live = ollama || args.Contains("--live", StringComparer.Ordinal);

if (ollama && !await OllamaIsRunningAsync().ConfigureAwait(false))
{
    Console.Error.WriteLine("Ollama does not answer on http://localhost:11434. Start it and try again.");
    return 1;
}

using IChatClient model = ollama ? CreateOllamaClient(args) : live ? CreateLiveClient() : new ScriptedModel();

// The agent always works on a fresh copy. The original sample stays broken for the next run.
var workspace = Workspace.CopyToTemp(FindSampleWorkspace());

var files = new WorkspaceTools(workspace, commandTimeout: TimeSpan.FromMinutes(2));
AIFunction[] tools =
[
    AIFunctionFactory.Create(files.ListFiles, "list_files"),
    AIFunctionFactory.Create(files.ReadFile, "read_file"),
    AIFunctionFactory.Create(files.EditFile, "edit_file"),
    AIFunctionFactory.Create(files.RunCommand, "run_command"),
];

const string systemPrompt = """
    You fix bugs in a small .NET code base. Use the tools: look at the code, run the tests,
    make the smallest change that fixes the bug, then run the tests again.
    When you are done, say in plain text what you changed.
    """;

const string task = """
    A customer paid 25 UAH and got 2 bonus points. They expected 3, because 2.5 should round up.
    Find where we round bonus points and fix it.
    """;

var modelName = model.GetService<ChatClientMetadata>()?.DefaultModelId;
Console.WriteLine(live ? $"Model: {modelName}" : "Model: scripted (no API key needed)");
Console.WriteLine();

var harness = new Harness(model, tools, new Policy(workspace), ConsoleApproval.Ask,
    ct => files.RunCommand("dotnet test", ct), maxSteps: 15, Console.Out);
var result = await harness.RunAsync(systemPrompt, task).ConfigureAwait(false);

Console.WriteLine();
Console.WriteLine(result.Answer);
Console.WriteLine();
Console.WriteLine(result.TestsPass switch
{
    true => "Checked by the harness: tests pass.",
    false => "Checked by the harness: tests FAIL.",
    null => "No files were changed.",
});
Console.WriteLine($"The copy is in {workspace.Root}");
return 0;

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

    throw new DirectoryNotFoundException("sample-workspace not found. Run it from the repository.");
}

static async Task<bool> OllamaIsRunningAsync()
{
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        using var response = await http.GetAsync(new Uri("http://localhost:11434/api/version")).ConfigureAwait(false);
        return response.IsSuccessStatusCode;
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
        return false;
    }
}

// "--ollama" uses qwen3:8b, "--ollama <model>" any other model that supports tools.
static IChatClient CreateOllamaClient(string[] args)
{
    var next = args.SkipWhile(a => a != "--ollama").Skip(1).FirstOrDefault();
    var modelId = next is null || next.StartsWith("--", StringComparison.Ordinal) ? "qwen3:8b" : next;

    return new OpenAIClient(new ApiKeyCredential("local"), new OpenAIClientOptions { Endpoint = new Uri("http://localhost:11434/v1") })
        .GetChatClient(modelId)
        .AsIChatClient();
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
