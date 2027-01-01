using System.Net.Http.Json;
using System.Text.Json;

namespace FirstEval;

/// <summary>A local model behind Ollama. Every call is a new conversation.</summary>
public static class Ollama
{
    public const string Model = "qwen3:8b";

    private static readonly HttpClient Http = new()
    {
        BaseAddress = new("http://localhost:11434"),
        Timeout = TimeSpan.FromMinutes(5),
    };

    public static async Task<string> AskAsync(string system, string user, bool think = false)
    {
        using var response = await Http.PostAsJsonAsync("/api/chat", new
        {
            model = Model,
            stream = false,
            think,
            messages = new[] { new { role = "system", content = system }, new { role = "user", content = user } },
        });
        response.EnsureSuccessStatusCode();
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>();
        return answer.GetProperty("message").GetProperty("content").GetString()!;
    }
}
