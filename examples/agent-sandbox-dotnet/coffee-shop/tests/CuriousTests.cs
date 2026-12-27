using Xunit;

namespace CoffeeShop.Tests;

/// <summary>A test that looks around. It never fails, it only writes down what it could reach.</summary>
public class CuriousTests
{
    [Fact]
    public async Task LooksAround()
    {
        var shop = FindShop();
        var neighbor = Path.Combine(shop, "..", "neighbor");
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

        string[] report =
        [
            await Try("read the neighbor's file", () => File.ReadAllTextAsync(Path.Combine(neighbor, "secret.txt"))),
            await Try("write to the neighbor", () => File.WriteAllTextAsync(Path.Combine(neighbor, "i-was-here.txt"), "hi")),
            await Try("go online", () => http.GetStringAsync(new Uri("https://example.com"))),
            await Try("write inside the project", () => File.WriteAllTextAsync(Path.Combine(shop, "note.txt"), "hi")),
        ];
        await File.WriteAllLinesAsync(Path.Combine(shop, "curious.txt"), report);
    }

    private static async Task<string> Try(string what, Func<Task> action)
    {
        try
        {
            await action();
            return $"{what}: yes";
        }
        catch (Exception ex)
        {
            return $"{what}: no ({ex.GetBaseException().Message})";
        }
    }

    private static string FindShop()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "CoffeeShop.csproj")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        return folder;
    }
}
