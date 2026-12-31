using System.Diagnostics;
using MiniFactory;

// dotnet run --project src/MiniFactory [output folder]
var root = Directory.GetCurrentDirectory();
var output = Path.GetFullPath(args.FirstOrDefault() ?? ".factory");
if (Directory.Exists(output))
{
    Console.Error.WriteLine($"{output} already exists. Look at it, then delete it or choose another folder.");
    return 1;
}

// The shop gets its own repository, so the factory never touches the one you are in.
var repo = Path.Combine(output, "repo");
Directory.CreateDirectory(repo);
Directory.CreateDirectory(Path.Combine(output, "reports"));
foreach (var file in Directory.EnumerateFiles("shop", "*", SearchOption.AllDirectories)
    .Select(file => Path.GetRelativePath("shop", file))
    .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj")))
{
    Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(repo, file))!);
    File.Copy(Path.Combine(root, "shop", file), Path.Combine(repo, file));
}

await Shell.GitAsync(repo, "init", "-q", "-b", "main");
await Shell.GitAsync(repo, "add", "-A");
await Shell.GitAsync(repo, "commit", "-q", "-m", "The shop");

var agent = new Agent("claude-haiku-5-5");
var factory = new Factory(repo, output, agent);
var clock = Stopwatch.StartNew();
await Parallel.ForEachAsync(Directory.GetFiles("issues", "*.md").Order(),
    new ParallelOptions { MaxDegreeOfParallelism = 4 },
    async (issue, _) =>
    {
        var result = await factory.RunAsync(issue);
        Console.WriteLine($"{clock.Elapsed:mm\\:ss}  {result.Issue,-17} {result.Outcome,-14} repairs: {result.Repairs}");
    });

Console.WriteLine($"{agent.Calls} calls, ${agent.CostUsd:0.00}. Read the reports in {Path.GetRelativePath(root, output)}, then merge by hand.");
return 0;
