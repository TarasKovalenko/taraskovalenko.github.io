# A first eval (.NET 10)

A runnable companion project for the article **Forty Minutes for an Espresso: What Evals Are and Why You Test a Model**.

A local model reads coffee shop reviews and returns JSON: the topic, whether the customer is happy, and a
reply. The eval counts how often it is right.

```bash
dotnet run
```

This grades the saved answers. It needs only the .NET 10 SDK or newer: no model and no key.

- [`cases`](cases) the reviews and what a person expects. `first` was used to improve the prompt, `fresh` was not
- [`prompts`](prompts) three versions of the prompt, and the prompt of the judge
- [`answers`](answers) every answer of qwen3:8b, as it came out
- [`Checks.cs`](Checks.cs) the checks in code
- [`known-replies.json`](known-replies.json) replies that a person has judged, to test the judge
- [`judgements`](judgements) what the judge said about them

## Ask the model again

You need [Ollama](https://ollama.com) and `ollama pull qwen3:8b` (about 5 GB). These commands overwrite the saved
answers, and your numbers will be a little different.

```bash
dotnet run -- ask first b 10        # cases, prompt, runs
dotnet run -- ask first b+think 3   # the model thinks first, much slower
dotnet run -- judge
```

To try your own prompt, save it as `prompts/d.txt` and run `dotnet run -- ask first d 10`.
