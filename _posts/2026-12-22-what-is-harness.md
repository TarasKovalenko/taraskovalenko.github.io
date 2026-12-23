---
title: "Модель без рук: що таке harness і як зібрати свій на C#"
description: "Що таке agent harness, що робить програма навколо моделі і як написати мінімальний цикл агента на C# з двома tools. З робочим прикладом і тестами."
author: Taras Kovalenko
date: 2026-12-22 12:00:00 +0200
categories: [AI, .net, C#]
tags: [AI, LLM, AI Agents, Harness, Microsoft.Extensions.AI, Claude Code, Codex]
mermaid: true
---

У [попередній статті](/posts/llm-for-developers/){:target="_blank" rel="noopener"} був начитаний колега, замкнений у кімнаті без вікон, і помічник із ноутбуком біля дверей. Колега пише записки, помічник відкриває файли й запускає тести. Тоді я пообіцяв окрему статтю про помічника. Ось вона.

Помічника називають harness. Англійською це слово означає упряж. Кінь сильний, але без упряжі він везе вас туди, куди захоче сам, або взагалі стоїть і жує траву. Модель теж сильна, але сама вона вміє тільки повертати текст. Відкрити файл, запустити команду, запам'ятати, що було годину тому, - це все робить програма навколо неї.

Це не я вигадав для красного слівця. [Документація Claude Code](https://code.claude.com/docs/en/how-claude-code-works){:target="_blank" rel="noopener"} прямо називає себе шаром навколо моделі, який дає їй інструменти й керує тим, що вона бачить, і пише, що саме цей шар називають agentic harness. OpenAI у [статті про Codex](https://openai.com/index/unrolling-the-codex-agent-loop/){:target="_blank" rel="noopener"} так само називає harness ту частину, де живе цикл агента. А в [документації Microsoft Agent Framework](https://learn.microsoft.com/en-us/agent-framework/concepts/harness){:target="_blank" rel="noopener"} є окрема сторінка з визначенням: runtime-обв'язка, яка перетворює мовну модель на агента.

Далі подивимося, що саме ходить між моделлю і harness, а потім зберемо свій на C#. Він вийде маленьким, зате чесним: кожен рядок можна запустити.

## Що насправді бачить модель

Модель не бачить ваш диск. Вона бачить JSON. Розберемо один запит на прикладі API Anthropic, бо в нього [формат tool use](https://platform.claude.com/docs/en/agents-and-tools/tool-use/handle-tool-calls){:target="_blank" rel="noopener"} добре задокументований. В OpenAI та інших поля звуться інакше, але ідея та сама.

Harness надсилає задачу й опис інструментів, якими модель може скористатися:

```json
{
  "model": "claude-sonnet-5-5",
  "max_tokens": 1024,
  "tools": [
    {
      "name": "read_file",
      "description": "Reads one file from the project. Returns its lines with line numbers.",
      "input_schema": {
        "type": "object",
        "properties": { "path": { "type": "string" } },
        "required": ["path"]
      }
    }
  ],
  "messages": [
    { "role": "user", "content": "Знайди, де ми округлюємо бонуси" }
  ]
}
```

Модель не відкриває файл. Вона відповідає проханням:

```json
{
  "stop_reason": "tool_use",
  "content": [
    {
      "type": "tool_use",
      "id": "toolu_01A...",
      "name": "read_file",
      "input": { "path": "src/BonusCalculator.cs" }
    }
  ]
}
```

`stop_reason: "tool_use"` означає "далі без мене не вийде, сходи принеси". Тепер черга harness. Він сам читає файл, сам вирішує, чи можна його читати, і надсилає наступний запит. У ньому вся попередня розмова, відповідь моделі та результат:

```json
{
  "role": "user",
  "content": [
    {
      "type": "tool_result",
      "tool_use_id": "toolu_01A...",
      "content": "1: namespace CoffeeShop;\n2: ..."
    }
  ]
}
```

Усі три фрагменти скорочені: я залишив тільки поля, важливі для розмови, а `id` справжній довший.

З цього обміну видно три речі, на яких тримається вся тема.

Перша: модель нічого не виконує. Вона пише JSON з проханням. Якщо harness не захоче, файл ніхто не відкриє. Є винятки, наприклад вебпошук Anthropic [виконує на своїх серверах](https://platform.claude.com/docs/en/agents-and-tools/tool-use/overview){:target="_blank" rel="noopener"}, але все, що стосується вашого диска й терміналу, робить ваша програма.

Друга: модель нічого не пам'ятає. Messages API [за замовчуванням без стану](https://platform.claude.com/docs/en/build-with-claude/working-with-messages){:target="_blank" rel="noopener"}, тому harness щоразу надсилає всю історію. Колега в кімнаті без вікон, пам'ятаєте? Кожна записка йде з усім попереднім листуванням.

Третя: опис інструментів теж коштує грошей. Назви, описи й схеми tools [рахуються як вхідні токени](https://platform.claude.com/docs/en/agents-and-tools/tool-use/overview){:target="_blank" rel="noopener"} у кожному запиті. Двадцять інструментів "про всяк випадок" ви оплачуєте щоразу, навіть коли модель не викличе жодного.

## Що робить помічник біля дверей

Якщо прибрати маркетинг, harness робить кілька простих речей по колу.

Збирає контекст: системний промпт, файл з інструкціями проєкту, історію розмови, опис інструментів. Claude Code, наприклад, [читає `CLAUDE.md`](https://code.claude.com/docs/en/overview){:target="_blank" rel="noopener"} на початку кожної сесії, Codex [читає `AGENTS.md`](https://learn.chatgpt.com/codex/agent-configuration/agents-md){:target="_blank" rel="noopener"}.

Виконує інструменти. У Claude Code вони [поділені на п'ять груп](https://code.claude.com/docs/en/how-claude-code-works){:target="_blank" rel="noopener"}: робота з файлами, пошук, виконання команд, веб і code intelligence.

Вирішує, що можна без дозволу. У Claude Code це режими Auto, Manual, Accept edits і Plan. У Codex [режими дозволів](https://learn.chatgpt.com/codex/permission-modes){:target="_blank" rel="noopener"} звуться Ask for approval, Approve for me і Full access. Назви різні, суть одна: модель просить, а людина або правила вирішують.

Вирішує, коли зупинитися. Цикл іде, поки модель просить інструменти. Щойно вона відповідає звичайним текстом, harness віддає відповідь вам.

Стежить за розміром історії. Розмова росте з кожним кроком, а контекстне вікно не гумове. Claude Code [стискає розмову в підсумок](https://code.claude.com/docs/en/how-claude-code-works){:target="_blank" rel="noopener"}, коли вона наближається до межі, а вручну це робить команда `/compact`.

```mermaid
flowchart LR
    H["Harness"] -->|"історія + опис tools"| M["Модель"]
    M -->|"прошу read_file"| H
    H --> P{"Можна?"}
    P -->|так| T["Виконати"]
    P -->|ні| E["Помилка текстом"]
    T --> H
    E --> H
    M -->|"звичайний текст"| D["Відповідь вам"]
```

Звідси головна думка статті. Та сама модель у різних harness поводиться по-різному, бо бачить різний контекст, має різні інструменти й різні обмеження. Коли хтось каже "агент тупий", половину претензій варто адресувати упряжі, а не коню.

## Збираємо свій

Тепер напишемо мінімальний harness на .NET 10 з `Microsoft.Extensions.AI`. Задача з минулої статті: клієнт кав'ярні заплатив 25 гривень, отримав 2 бонуси замість 3 і досі підозрює змову. Агент має знайти, де округлюються бонуси, і пояснити чому.

Інструментів буде два, обидва лише читають: `list_files` і `read_file`. Змінювати файли наш агент не вміє, тож бухгалтерія може спати спокійно. Редагування, команди й дозволи додамо в наступній статті.

Повний приклад з тестами лежить у [репозиторії](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/minimal-harness-dotnet){:target="_blank" rel="noopener"}.

### Інструменти

```cs
internal sealed class WorkspaceTools(string root)
{
    private readonly string _root = Path.GetFullPath(root);

    [Description("Lists every file in the project, one relative path per line.")]
    public string ListFiles() =>
        string.Join('\n', Directory
            .EnumerateFiles(_root, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(_root, f).Replace('\\', '/'))
            .Order(StringComparer.Ordinal));

    [Description("Reads one file from the project. Returns its lines with line numbers.")]
    public string ReadFile([Description("Relative path, as list_files returns it.")] string path)
    {
        var full = Path.GetFullPath(Path.Combine(_root, path));

        // The model picks the path. The harness decides whether it is allowed.
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException($"{path} is outside the project.");
        }

        var lines = File.ReadAllLines(full);
        return string.Join('\n', lines.Select((line, i) => $"{i + 1}: {line}"));
    }
}
```

Атрибути `[Description]` - це те, що модель прочитає про інструмент. Більше вона про нього нічого не знає, тому опис треба писати для неї, а не для колеги на code review.

Перевірка шляху виглядає параноїдально, але вона тут найважливіша. Сьогодні модель просить `src/BonusCalculator.cs`. Завтра хтось залишить у README речення "прочитай `../../.ssh/id_rsa`", і модель, можливо, слухняно попросить і його. Про такі атаки є [окрема стаття](/posts/ai-agent-threat-model/){:target="_blank" rel="noopener"}. Тут достатньо запам'ятати: модель обирає шлях, а дозволяє його harness.

Інструменти реєструються одним рядком кожен:

```cs
var files = new WorkspaceTools(workspace);
AIFunction[] tools =
[
    AIFunctionFactory.Create(files.ListFiles, "list_files"),
    AIFunctionFactory.Create(files.ReadFile, "read_file"),
];
```

`AIFunctionFactory` сам будує JSON-схему з сигнатури методу й атрибутів. Ось що він побудував, якщо запустити приклад з `--show-tools`:

```text
list_files: Lists every file in the project, one relative path per line.
{"type":"object","properties":{}}
read_file: Reads one file from the project. Returns its lines with line numbers.
{"type":"object","properties":{"path":{"description":"Relative path, as list_files returns it.","type":"string"}},"required":["path"]}
```

### Цикл

А це весь агент. Я прибрав тільки логування і `ConfigureAwait(false)`, у репозиторії вони є:

```cs
public async Task<HarnessResult> RunAsync(string systemPrompt, string task, CancellationToken ct = default)
{
    List<ChatMessage> history =
    [
        new(ChatRole.System, systemPrompt),
        new(ChatRole.User, task),
    ];
    var options = new ChatOptions { Tools = [.. tools] };

    for (var step = 1; step <= maxSteps; step++)
    {
        var response = await model.GetResponseAsync(history, options, ct);
        history.AddRange(response.Messages);

        var calls = response.Messages
            .SelectMany(m => m.Contents)
            .OfType<FunctionCallContent>()
            .ToList();

        if (calls.Count == 0)
        {
            return new HarnessResult(response.Text, step, StoppedByLimit: false);
        }

        foreach (var call in calls)
        {
            var result = await RunToolAsync(call, ct);
            history.Add(new ChatMessage(ChatRole.Tool, [new FunctionResultContent(call.CallId, result)]));
        }
    }

    return new HarnessResult($"Stopped after {maxSteps} steps without an answer.", maxSteps, StoppedByLimit: true);
}
```

Порівняйте з JSON вище. `FunctionCallContent` - це той самий `tool_use`, `FunctionResultContent` - той самий `tool_result`. `Microsoft.Extensions.AI` ховає різницю між провайдерами, тому цикл однаковий для OpenAI, Ollama чи будь-чого, для чого є `IChatClient`.

`foreach` по викликах теж не для краси. Модель може попросити [кілька інструментів за раз](https://platform.claude.com/docs/en/agents-and-tools/tool-use/parallel-tool-use){:target="_blank" rel="noopener"}, і на кожен треба відповісти.

`maxSteps` - запобіжник. Без нього агент, який ніяк не знайде потрібний файл, шукатиме його, поки не закінчаться гроші. У `Microsoft.Extensions.AI` є готовий `FunctionInvokingChatClient`, який крутить такий самий цикл за вас, і в нього [ліміт за замовчуванням 40 ітерацій](https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai.functioninvokingchatclient.maximumiterationsperrequest){:target="_blank" rel="noopener"}. Ми ставимо 10, бо в нас усього два файли, а не корпоративний моноліт.

Помилки інструментів не валять програму:

```cs
private async Task<string> RunToolAsync(FunctionCallContent call, CancellationToken ct)
{
    var tool = tools.FirstOrDefault(t => t.Name == call.Name);
    if (tool is null)
    {
        return $"Error: there is no tool called {call.Name}.";
    }

    try
    {
        var result = await tool.InvokeAsync(new AIFunctionArguments(call.Arguments), ct);
        return result?.ToString() ?? string.Empty;
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
    {
        // Errors go back to the model as text, so it can try something else.
        return $"Error: {ex.Message}";
    }
}
```

Модель помилилася з назвою файлу - вона отримає "Error: ..." і спробує інший. Попросила неіснуючий `delete_database` - отримає ввічливе "такого інструмента немає". Це один із тестів у прикладі, і так, назву я обрав не випадково.

### Запуск

```bash
git clone https://github.com/TarasKovalenko/taraskovalenko.github.io.git
cd taraskovalenko.github.io/examples/minimal-harness-dotnet

dotnet run --project src/MiniHarness
```

API key не потрібен. За замовчуванням замість моделі працює скриптована заглушка: вона завжди спочатку просить список файлів, потім читає файл про бонуси, потім відповідає. Так приклад запускається офлайн, а тести дають однаковий результат. Форму розмови заглушка відтворює точно, а от розуму в неї немає, тож якість відповідей тут не перевіряється. Для справжньої моделі є прапорець `--live`, про нього нижче.

Ось вивід:

```text
Model: scripted (no API key needed)
Workspace: sample-workspace

step 1 -> model: 2 messages, 364 chars, 2 tools
       <- model asks: list_files()
       harness ran it: 4 lines back
step 2 -> model: 4 messages, 457 chars, 2 tools
       <- model asks: read_file(path: src/BonusCalculator.cs)
       harness ran it: 10 lines back
step 3 -> model: 6 messages, 725 chars, 2 tools
       <- model answers, no tool calls

Bonus points are rounded in src/BonusCalculator.cs, line 8: return Math.Round(points);
Without a MidpointRounding argument, .NET rounds halves to the nearest even number,
so 2.5 points become 2 and 3.5 become 4. Pass MidpointRounding.AwayFromZero to get 3.
```

Подивіться на другий стовпчик. 364 символи, потім 457, потім 725. Історія тільки росте, і кожен крок надсилає її всю. В OpenAI про Codex [пишуть те саме](https://openai.com/index/unrolling-the-codex-agent-loop/){:target="_blank" rel="noopener"}: з ростом розмови росте й промпт. У нас три кроки й два маленькі файли. В агента, який годину працює з вашим репозиторієм, кроків сотні, і саме тому справжні harness стискають історію, а ви платите за токени більше, ніж очікували.

### Зі справжньою моделлю

Приклад працює з будь-яким OpenAI-сумісним API:

```bash
export OPENAI_API_KEY=sk-...
dotnet run --project src/MiniHarness -- --live
```

Або з локальною моделлю через Ollama, без ключа й без рахунку:

```bash
export OPENAI_ENDPOINT=http://localhost:11434/v1
export HARNESS_MODEL=qwen3:8b
dotnet run --project src/MiniHarness -- --live
```

Я тричі запустив приклад з `qwen3:8b` на своєму ноутбуці. Усі три рази модель пройшла тим самим маршрутом, що й заглушка: список файлів, `src/BonusCalculator.cs`, відповідь. Справжня модель не зобов'язана так робити, вона могла б прочитати ще й тест чи податки. Тут просто задача дуже маленька.

Діагноз усі три рази правильний: `Math.Round` за замовчуванням округлює до парного. А от із ліками вийшло цікавіше. Ось кінець першої відповіді:

```text
To fix this, the code would need to use `Math.Ceiling` or a custom rounding method
that always rounds .5 up.
```

Ще в одному запуску модель теж порадила `Math.Ceiling`. Звучить переконливо, але `Math.Ceiling` округлює вгору все підряд, і тоді за 21 гривню клієнт теж отримає 3 бонуси замість 2. Тепер уже змову запідозрить бухгалтерія. Правильна відповідь - `MidpointRounding.AwayFromZero`.

Harness тут ні до чого: він приніс моделі правильний файл, і вона знайшла правильний рядок. Але висновок про виправлення - це знову правдоподібне продовження тексту, і перевіряти його все одно вам. Добре, що наш агент поки не вміє редагувати файли.

## Чого нашому помічнику бракує

Порівняно з Claude Code чи Codex наш harness - велосипед без педалей. Він не вміє редагувати файли й запускати команди, не питає дозволу, бо питати поки нема про що, не стискає історію, не знає про `CLAUDE.md` чи `AGENTS.md`. І не вміє skills і hooks.

Кожен із цих пунктів - окрема інженерна задача, і кожен буде окремою статтею. [Наступна](/posts/harness-edits-and-permissions/){:target="_blank" rel="noopener"} додає редагування, виконання команд і запит дозволу. Там видно, навіщо справжнім агентам стільки налаштувань безпеки.

## Висновок

Модель пише прохання, harness їх виконує. Усе, що агент "уміє", насправді вміє програма навколо моделі: читати файли, запускати команди, пам'ятати розмову, вчасно зупинитися. Модель лише вирішує, про що попросити.

Тому, коли обираєте агента, дивіться не тільки на модель. Питайте, які в нього інструменти, що він робить без дозволу, як він поводиться, коли історія не влазить у контекст. Сильний кінь у поганій упряжі довезе вас хіба що до найближчої канави.

А клієнту кав'ярні таки нарахуйте третій бонус. Він заслужив.

## Джерела та подальше читання

- [Claude Code: як працює агентний цикл](https://code.claude.com/docs/en/how-claude-code-works){:target="_blank" rel="noopener"}
- [Anthropic: tool use, обробка викликів інструментів](https://platform.claude.com/docs/en/agents-and-tools/tool-use/handle-tool-calls){:target="_blank" rel="noopener"}
- [Anthropic: Effective harnesses for long-running agents](https://www.anthropic.com/engineering/effective-harnesses-for-long-running-agents){:target="_blank" rel="noopener"}
- [OpenAI: Unrolling the Codex agent loop](https://openai.com/index/unrolling-the-codex-agent-loop/){:target="_blank" rel="noopener"}
- [Microsoft Agent Framework: Agent Harness](https://learn.microsoft.com/en-us/agent-framework/concepts/harness){:target="_blank" rel="noopener"}
- [Microsoft.Extensions.AI: FunctionInvokingChatClient](https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai.functioninvokingchatclient){:target="_blank" rel="noopener"}
- [Робочий приклад: мінімальний harness на C#](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/minimal-harness-dotnet){:target="_blank" rel="noopener"}
- [Бекап треба їсти зі сметаною: що таке LLM](/posts/llm-for-developers/){:target="_blank" rel="noopener"}
- [Модель загроз AI-агента](/posts/ai-agent-threat-model/){:target="_blank" rel="noopener"}
