// Stop: the model thinks it is done. Run the tests before we agree.
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

using var stop = JsonDocument.Parse(Console.OpenStandardInput());
var secondTry = stop.RootElement.GetProperty("stop_hook_active").GetBoolean();

using var tests = Process.Start(new ProcessStartInfo("dotnet", ["test", "CoffeeShop.csproj"])
{
    WorkingDirectory = Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR"),
    RedirectStandardOutput = true,
})!;
var output = tests.StandardOutput.ReadToEnd();
tests.WaitForExit();

if (tests.ExitCode == 0)
{
    return 0;
}

// The first time, send the model back to work. The second time, stop and tell the person.
var answer = secondTry
    ? new JsonObject { ["systemMessage"] = "Tests still fail. Look at them yourself." }
    : new JsonObject { ["decision"] = "block", ["reason"] = $"The tests fail:\n{output[^Math.Min(output.Length, 3000)..]}" };
Console.WriteLine(answer.ToJsonString());
return 0;
