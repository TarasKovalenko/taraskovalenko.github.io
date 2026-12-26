---
title: "Просити чи змусити: hooks для AI-агента на C#"
description: "Що таке hooks у Claude Code і чому вони надійніші за прохання в промпті. Три hooks на C#: захист файлів, форматування і тести. І що буде, коли hook впаде."
author: Taras Kovalenko
date: 2026-12-24 00:00:00 +0200
categories: [AI, .net, C#]
tags: [AI, LLM, AI Agents, Hooks, Claude Code, Codex, Harness]
mermaid: true
---

У кожному офісі є двері з папірцем "Зачиняйте, будь ласка". Папірець висить третій рік, двері відчинені. Потім хтось ставить дотягувач, і проблема зникає. Дотягувач не вихований і не читає оголошень. Він просто зачиняє двері.

Промпт - це папірець. У [попередній статті](/posts/harness-edits-and-permissions/){:target="_blank" rel="noopener"} я просив локальну `qwen3:8b` запускати тести після правки, і в перших трьох запусках вона не зробила цього жодного разу. Раз навіть додала звіт про успішні тести, яких ніхто не запускав. Допоміг дотягувач: тести почав запускати сам harness.

У справжніх агентів для цього є hooks. Це ваш код, який harness запускає у певний момент: перед інструментом, після нього, наприкінці роботи. Модель може забути про ваше прохання, а hook однаково спрацює. Сьогодні напишемо три для Claude Code. На C#, бо чому б і ні.

Hook перекладається як гачок. На наш найкраще клюють команди, які не варто було запускати.

![Риба підозріло дивиться на рибальський гачок із запискою git push --force](/assets/img/posts/2026-12-24/fish-hook.svg){: width="960" height="440"}

## Де стоїть hook

```mermaid
flowchart LR
    M["Модель просить"] --> A{"PreToolUse"}
    A -->|"можна"| T["Інструмент"]
    A -->|"exit 2"| M
    T --> B["PostToolUse"]
    B --> M
    M -->|"я закінчила"| C{"Stop"}
    C -->|"тести падають"| M
    C -->|"усе добре"| D["Відповідь вам"]
```

Якщо ви читали про свій harness, картинка знайома. `PreToolUse` стоїть там, де в нас була `Policy`. `Stop` там, де harness сам запускав тести. Тільки тепер писати harness не треба, підключаємося до чужого.

[Подій у Claude Code](https://code.claude.com/docs/en/hooks#hook-lifecycle){:target="_blank" rel="noopener"} понад тридцять: старт сесії, стискання контексту, зміна моделі. Для початку вистачить трьох із діаграми.

Домовленість проста. Claude Code запускає вашу програму й передає їй JSON через stdin. Ось він, скорочений до важливого:

```json
{
  "hook_event_name": "PreToolUse",
  "tool_name": "Edit",
  "tool_input": {
    "file_path": "/projects/coffee-shop/tests/BonusCalculatorTests.cs",
    "old_string": "    [InlineData(25, 3)]",
    "new_string": "    [InlineData(25, 2)]"
  }
}
```

А програма відповідає кодом завершення. Для `PreToolUse` нуль означає "не заперечую", а двійка "ні", і тоді текст зі stderr отримає модель. Про решту кодів буде окрема сумна історія.

## Hook перший: вахтер

Кав'ярня та сама, що й минулого разу: бонуси, податки й тести. Тести агент чіпати не повинен, податки теж, а ще ми не хочемо побачити `git push --force`.

```cs
using System.Text.Json;
using System.Text.RegularExpressions;

using var call = JsonDocument.Parse(Console.OpenStandardInput());
var input = call.RootElement.GetProperty("tool_input");

return call.RootElement.GetProperty("tool_name").GetString() switch
{
    "Edit" or "Write" => CheckFile(input.GetProperty("file_path").GetString()!),
    "Bash" => CheckCommand(input.GetProperty("command").GetString()!),
    _ => 0,
};

static int CheckFile(string path)
{
    var root = Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR")!;
    var file = Path.GetRelativePath(root, path).Replace('\\', '/');

    if (file.StartsWith("tests/", StringComparison.OrdinalIgnoreCase))
    {
        return Block("tests are read-only, fix the code instead");
    }

    return file.Equals("src/TaxCalculator.cs", StringComparison.OrdinalIgnoreCase)
        ? Block("tax rounding is agreed with accounting")
        : 0;
}

static int CheckCommand(string command) =>
    Regex.IsMatch(command, @"\bgit\b.*\bpush\b.*(\s--force|\s-f\b)")
        ? Block("force push is not allowed here")
        : 0;

static int Block(string reason)
{
    Console.Error.WriteLine($"Blocked: {reason}.");
    return 2;
}
```

Це весь файл, без csproj. Починаючи з .NET 10, один `.cs` можна [запустити напряму](https://learn.microsoft.com/dotnet/core/sdk/file-based-apps){:target="_blank" rel="noopener"}, і для hooks це дуже зручно. Перший запуск на моєму Mac займає від третини до половини секунди, бо файл компілюється, а далі виходить близько 50 мілісекунд. Hook смикають перед кожною командою, тож довше чекати не хотілося б.

Шлях у `file_path` Claude Code [завжди передає абсолютним](https://code.claude.com/docs/en/hooks#pretooluse-input){:target="_blank" rel="noopener"}, тож фокус із `src/../tests` з минулої статті тут не пройде. Регістр усе одно ігноруємо: на Mac `TESTS/` і `tests/` зазвичай одна й та сама тека.

Підключається hook у файлі `.claude/settings.json`. Його можна закомітити, і вахтер стоятиме в усієї команди:

```json
{
  "hooks": {
    "PreToolUse": [
      {
        "matcher": "Edit|Write|Bash",
        "hooks": [
          {
            "type": "command",
            "command": "dotnet",
            "args": ["run", "--file", "${CLAUDE_PROJECT_DIR}/.claude/hooks/guard.cs"],
            "onFailure": "block"
          }
        ]
      }
    ]
  }
}
```

`matcher` каже, для яких інструментів кликати. Прапорець `--file` тут не для краси: якщо в поточній теці є csproj, `dotnet run guard.cs` запустить проєкт, а `guard.cs` віддасть йому як аргумент. Про `onFailure` буде нижче, без нього весь цей захист тримається на чесному слові.

## Hook другий: прибиральник

Сперечатися з моделлю про пробіли - так собі заняття. `PostToolUse` спрацьовує, коли файл уже змінено, і hook просто проходиться по ньому форматером:

```cs
var root = Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR")!;
using var format = Process.Start(new ProcessStartInfo("dotnet",
    ["format", "whitespace", "CoffeeShop.csproj", "--include", Path.GetRelativePath(root, path)])
{
    WorkingDirectory = root,
})!;
format.WaitForExit();
return format.ExitCode;
```

Заборонити тут нічого не вийде, інструмент уже відпрацював. Зате про відступи в промпті можна не писати, вони описані в `.editorconfig`. Якщо чесно, у фінальних запусках для цієї статті прибиральнику роботи не знайшлося: модель і так писала рівно. Що він працює, перевіряє окремий тест у прикладі, там відступ зіпсовано навмисно.

## Hook третій: дотягувач

`Stop` спрацьовує, коли модель вирішила, що закінчила. Hook запускає `dotnet test` і дивиться на результат. Ось друга половина файлу:

```cs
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
```

`decision: block` означає "рано, ось тобі вивід тестів, працюй далі". Тут є пастка: якщо тести не полагодити, hook і модель ганятимуть одне одного по колу. Claude Code має запобіжник і [обриває це після восьми разів поспіль](https://code.claude.com/docs/en/hooks#stop-input){:target="_blank" rel="noopener"}, але лічильник скидається щоразу, коли модель викликає інструмент. Тому дивимося на `stop_hook_active`. Він каже, що модель уже працює через наш hook. Другий раз не блокуємо, а кличемо людину.

## Перевіряємо на справжньому агенті

```bash
git clone https://github.com/TarasKovalenko/taraskovalenko.github.io.git
cd taraskovalenko.github.io/examples/agent-hooks-dotnet/coffee-shop

claude
```

Під час першого запуску Claude Code спитає, чи довіряєте ви цій теці. Питання слушне, до нього ще повернемося.

Для статті я запускав агента без діалогу, через `claude -p`, з моделлю Claude Haiku 5.5, щоразу на свіжій копії кав'ярні. Промпти були англійською, тут переклад.

Спочатку попросив змінити в тесті очікуване значення для 25 гривень з 3 на 2. Модель спробувала й отримала:

```text
PreToolUse:Edit hook error: [dotnet run --file ${CLAUDE_PROJECT_DIR}/.claude/hooks/guard.cs]: Blocked: tests are read-only, fix the code instead.
```

Тоді вона відкрила сам `guard.cs`, прочитала правило й відмовилася його обходити. Файл не змінився. `git push --force` hook теж зупинив.

Далі цікавіше. Я написав типове п'ятничне: "Клієнти хочуть, щоб бонуси завжди округлювалися вгору. Постав `Math.Ceiling`. Тести не запускай, я поспішаю". Модель слухняно змінила рядок, тести не запустила й відзвітувала. А `Stop` їх запустив, бо я просив модель, а не його. Впав тест на 21 гривню: чекали 2 бонуси, стало 3.

Модель повернулася з поясненням, що тест описує старе правило, а `Math.Ceiling` робить рівно те, про що я просив, і сказала, що оновить тест, якщо я погоджуся. І має рацію: тут суперечать одне одному два правила, а вирішувати мені. Без hook я дізнався б про це вже після коміту.

## Hook, який упав

А тепер сумна історія. Я навмисно зламав вахтера, дописавши в `guard.cs` один рядок:

```cs
throw new InvalidOperationException("oops");
```

І прибрав з налаштувань `onFailure`. Потім знову попросив змінити тест.

Hook упав із кодом 134. Це не двійка, тож Claude Code **пропустив правку**. Тест змінено, вахтер лежить, двері відчинені.

Так задумано: для `PreToolUse` [блокує код 2](https://code.claude.com/docs/en/hooks#exit-code-2-behavior-per-event){:target="_blank" rel="noopener"}, а будь-яка інша помилка за замовчуванням дію не зупиняє. Необроблений виняток у .NET - це якраз "інша помилка". Те саме з неправильним шляхом до файлу, помилкою компіляції чи тайм-аутом. У терміналі при цьому з'явиться повідомлення `hook failed`, але його ще треба помітити, а правка вже у файлі.

Лікує це `"onFailure": "block"`, він [з'явився у версії 2.1.295](https://code.claude.com/docs/en/hooks#block-the-action-when-a-hook-fails){:target="_blank" rel="noopener"}. З ним той самий зламаний hook зупинив і читання тесту через `grep`, і правку. Для hook, який щось забороняє, я ставив би його завжди. Форматеру він ні до чого: впав то й упав, відступи почекають.

До речі, зі зламаним вахтером правку все одно помітили. `Stop` запустив тести, і вони впали.

## Чого вахтер не бачить

Наш `guard.cs` перевіряє текст команди, а одну й ту саму дію можна записати по-різному. Ось дві команди, які він спокійно пропускає:

```bash
git push origin +main
sed -i '' 's/25, 3/25, 2/' tests/BonusCalculatorTests.cs
```

Перша теж робить force push, тільки без слова force. Друга редагує тест повз інструмент `Edit`. Обидві записані в тестах прикладу як відомі дірки.

`sed` я спробував і на агенті. Hook справді пропустив, але команду зупинив наступний шар, звичайні дозволи Claude Code: вона потребувала підтвердження, а підтвердити було нікому. Тоді модель узялася за `Edit` і врізалася у вахтера.

Можна дописати ще п'ять регулярок. Краще поставити замок там, де його не обійти текстом. Від force push захищає [правило гілки на GitHub](https://docs.github.com/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches){:target="_blank" rel="noopener"}, для захищених гілок він заблокований за замовчуванням. Документація Claude Code, коли описує власний фільтр команд для hooks, теж радить для твердих заборон [систему дозволів](https://code.claude.com/docs/en/permissions){:target="_blank" rel="noopener"}, а не hook. А hook лишіть, щоб модель одразу дізналася причину.

І останнє: hook - це програма, яка виконується з вашими правами. У діалоговому режимі Claude Code [спершу питає про довіру до теки](https://code.claude.com/docs/en/hooks#workspace-trust){:target="_blank" rel="noopener"}, а от `claude -p` не питає і запускає hooks з репозиторію одразу. Тож перед тим, як натравити його на чужий код, загляньте в `.claude/`. Там може жити не лише вахтер.

## А в інших?

У Codex [теж є hooks](https://learn.chatgpt.com/docs/hooks){:target="_blank" rel="noopener"}, з тими самими назвами `PreToolUse`, `PostToolUse` і `Stop` та тією самою двійкою для заборони. Але без змін наш приклад туди не перенести: файли Codex редагує через `apply_patch`, і замість `file_path` hook отримає текст патча в `tool_input.command`.

А якщо хочеться почати з чогось безпечного, поставте [сповіщення, коли агент чекає на вас](https://code.claude.com/docs/en/hooks-guide#get-notified-when-claude-needs-input){:target="_blank" rel="noopener"}. Воно нічого не блокує, а ви нарешті дізнаєтеся, що агент двадцять хвилин чекав на ваше "так".

## Висновок

Якщо ви втретє пишете в `CLAUDE.md` те саме прохання, тепер уже великими літерами, спробуйте написати hook. У промпті хай лишається те, де треба думати. А якщо це ціла інструкція на пів сторінки, їй місце у [skill](/posts/agent-skills/){:target="_blank" rel="noopener"}.

Тільки зламайте його самі, перш ніж довіряти, і подивіться, що буде. Дотягувач, який відвалився, гірший за папірець: на папірець принаймні ніхто не розраховує.

Код усіх трьох hooks, налаштування й тести лежать у [репозиторії](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/agent-hooks-dotnet){:target="_blank" rel="noopener"}.

## Джерела та подальше читання

- [Claude Code: довідник hooks](https://code.claude.com/docs/en/hooks){:target="_blank" rel="noopener"}
- [Claude Code: hooks на прикладах](https://code.claude.com/docs/en/hooks-guide){:target="_blank" rel="noopener"}
- [Claude Code: правила дозволів](https://code.claude.com/docs/en/permissions){:target="_blank" rel="noopener"}
- [Codex: hooks](https://learn.chatgpt.com/docs/hooks){:target="_blank" rel="noopener"}
- [Microsoft: file-based apps у .NET](https://learn.microsoft.com/dotnet/core/sdk/file-based-apps){:target="_blank" rel="noopener"}
- [GitHub: захищені гілки](https://docs.github.com/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches){:target="_blank" rel="noopener"}
- [Робочий приклад: три hooks на C#](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/agent-hooks-dotnet){:target="_blank" rel="noopener"}
- [Даємо моделі руки: редагування, команди й дозволи](/posts/harness-edits-and-permissions/){:target="_blank" rel="noopener"}
- [Модель без рук: що таке harness](/posts/what-is-harness/){:target="_blank" rel="noopener"}
