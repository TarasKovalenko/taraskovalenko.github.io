---
title: "Коробка з написом Різне: skills для AI-агента і чому він їх не помічає"
description: "Що таке skill, як написати свій для рев'ю коду і чому агент його ігнорує. Порівнюємо три описи на справжньому агенті й додаємо skills у свій harness на C#."
author: Taras Kovalenko
date: 2026-12-26 11:38:00 +0200
categories: [AI, .net, C#]
tags: [AI, LLM, AI Agents, Skills, Claude Code, Codex, Harness]
mermaid: true
---

Майже в кожній квартирі є коробка з написом "Різне". У ній лежить саме той кабель, який вам зараз потрібен. Ви про це не дізнаєтеся, бо шукати почнете з коробки "Кабелі", а потім підете й купите новий.

Зі skills для AI-агента та сама історія. Можна написати чудову інструкцію, покласти її в проєкт, а агент пройде повз. Бо на коробці написано "Допомагає з кодом".

У [статті про hooks](/posts/agent-hooks/){:target="_blank" rel="noopener"} ми змушували агента робити те, що не можна забути. Сьогодні навчимо його того, чого він знати не може: правил конкретної кав'ярні. І подивимося, як один рядок опису вирішує, чи прочитає він їх узагалі.

## Що таке skill

Це тека з файлом `SKILL.md`. Зверху назва й опис, нижче звичайний текст: що робити і в якому порядку. Поруч можуть лежати інші файли, наприклад довідник або скрипт.

Чому не написати все в `CLAUDE.md`? Бо він потрапляє в контекст кожної сесії. Правила рев'ю їхатимуть із вами навіть тоді, коли ви просто питаєте, що робить метод. Skill завантажується частинами:

```mermaid
flowchart LR
    A["Назва й опис<br/>завжди в контексті"] -->|"завдання схоже"| B["SKILL.md<br/>уся інструкція"]
    B -->|"потрібні деталі"| C["Інші файли<br/>довідники, скрипти"]
```

Отже, спочатку модель бачить тільки напис на коробці. За ним і вирішує, чи відкривати.

Формат [відкритий](https://agentskills.io/specification){:target="_blank" rel="noopener"}, його розуміють і Claude Code, і Codex. Щоправда, шукають вони skills у різних теках, про це нижче.

## Пишемо skill для рев'ю

У нашої кав'ярні є правила, і з коду їх видно не всі. Ось файл `money-rules.md`:

```markdown
# Money rules

- Every `Math.Round` names its `MidpointRounding`. Bonus points use `AwayFromZero`.
- One receipt never gives more than 100 bonus points, whatever the promotion.
- A change to bonus points comes with a test for an amount that lands exactly on a half, such as 25 UAH.
- Changes to `TaxCalculator.cs` need a note that accounting agreed.
```

А ось сам skill, `.claude/skills/review-change/SKILL.md`:

```markdown
---
name: review-change
description: Reviews changes to the coffee shop code against the shop's own rules for money, bonus points and tests. Use for any question about a change, for example to review a diff, check whether it can be committed or merged, or find out what is wrong with it.
---

# Review a change

1. Read the diff. Review only what changed.
2. Read [money-rules.md](money-rules.md) and check every rule against the diff.
3. Look for a test that would fail without the change.

Start the answer with one line: `READY` or `NEEDS WORK`.
Then list the problems, worst first. For each one give the file, the line and the rule it breaks.
Do not praise the code and do not comment on style, the formatter does that.
```

Правила тут можна було б дописати просто в `SKILL.md`, вони короткі. Я виніс їх окремо, щоб показати третій рівень. У житті так роблять із довгими довідниками, а сам `SKILL.md` документація радить [тримати до 500 рядків](https://code.claude.com/docs/en/skills#add-supporting-files){:target="_blank" rel="noopener"}.

Рядок про похвалу теж не зайвий. Без нього рев'ю легко перетворюється на лист подяки.

## Що змінює skill

На рев'ю піде така зміна: щаслива година, потрійні бонуси.

```cs
// Happy hour: triple points from 15:00 to 17:00.
public static decimal HappyHourPointsFor(decimal amountUah)
{
    var points = amountUah / 10m * 3;
    return Math.Round(points);
}
```

Проблем тут кілька. На чеку в 75 гривень `Math.Round` без режиму округлить 22,5 до 22, а не до 23. Тестів немає. До речі, тест на 25 гривень із правил цю помилку не зловив би: 7,5 в обох режимах стає 8. Години з коментаря ніхто не перевіряє. І ще одна, якої з коду не видно: чек на 400 гривень дасть 120 балів, а більше ста кав'ярня не дає ніколи.

Я запускав Claude Haiku 5.5 через `claude -p`, щоразу на свіжій копії проєкту. Промпти були англійською, тут переклад.

Спершу прибрав skill і попросив перевірити зміну. Модель знайшла округлення, години й відсутність тестів. Добре рев'ю. Про ліміт у сто балів ні слова, і звідки б їй знати.

Зі skill відповідь почалася з `NEEDS WORK`, і ліміт був другим пунктом:

> `HappyHourPointsFor` has no cap, so a receipt of 400 UAH gives 120 points. The rule says one receipt never gives more than 100 bonus points, whatever the promotion.

Розумнішою модель не стала. Їй просто показали правила.

## Один рядок, який усе вирішує

Тепер найцікавіше. Текст skill я не чіпав, міняв тільки опис. Варіантів було три:

1. `Helps with code.` Та сама коробка "Різне".
2. Що робить skill і коли його брати: "коли просять переглянути diff, коміт чи pull request або сказати, чи можна зливати зміну".
3. Той, що вище: "для будь-якого питання про зміну", з прикладами про коміт, злиття і "що тут не так".

Перші два прогнав по п'ять разів на чотирьох запитах. Рахував, скільки разів модель сама викликала skill:

| Запит | "Helps with code" | Опис 2 | Опис 3 |
| :- | :-: | :-: | :-: |
| Переглянь мою незакомічену зміну | 0 з 5 | 5 з 5 | 2 з 2 |
| Чи можна її зливати? | 0 з 5 | 5 з 5 | 2 з 2 |
| Чи можна це комітити? | 0 з 5 | 2 з 5 | 5 з 5 |
| Глянь git diff. Щось не так? | 0 з 5 | 2 з 5 | 4 з 5 |

Двадцять запитів, і перший опис не спрацював жодного разу. Двічі модель, щоправда, сама натрапила на `money-rules.md`, коли переглядала файли проєкту. Розраховувати на таке не варто, хоча кабель у "Різному" теж іноді знаходиться випадково.

Другий опис виглядає пристойно, я б такий на рев'ю пропустив. Коміт там навіть згадано, але як те, що переглядають. А людина питає "можна комітити?". Для нас це очевидно те саме, для моделі як пощастить. Третій опис це майже виправив.

Вибірка маленька, модель одна, тож відсотків звідси не виводьте. Проте сам дослід коштує копійки: понад шістдесят запусків для цієї статті обійшлися приблизно в чверть долара.

І перевірте зворотний бік. Я ще питав, що робить `TaxCalculator`, і skill не ввімкнувся з жодним описом. Так і треба: коробка "Відкривати завжди" нічим не краща за "Різне".

### Коли skill мовчить

Спочатку спитайте самого агента, які skills він бачить. Якщо вашого немає, найперше перевірте теку й назву. Якщо є, перепишіть опис словами, якими ви справді просите. Головне ставте на початок: у Claude Code опис [обрізається після 1536 символів](https://code.claude.com/docs/en/skills#frontmatter-reference){:target="_blank" rel="noopener"}, а коли skills дуже багато, описи найменш уживаних [зникають зі списку](https://code.claude.com/docs/en/skills#skill-descriptions-are-cut-short){:target="_blank" rel="noopener"}.

А якщо чекати на здогадливість не хочеться, наберіть `/review-change`. З описом "Helps with code" це спрацювало тричі з трьох, бо вибирати моделі вже не треба.

## Skills у своєму harness

Якщо ви збирали [свій harness](/posts/what-is-harness/){:target="_blank" rel="noopener"}, додати туди skills нескладно. Потрібен список для системного промпту та інструмент, який віддає повний текст:

```cs
public string Listing() =>
    string.Join('\n', _skills.Values
        .OrderBy(s => s.Name, StringComparer.Ordinal)
        .Select(s => $"- {s.Name}: {s.Description}"));

[Description("Loads the full instructions of a skill. Call it before you start a task that matches a skill.")]
public string LoadSkill([Description("Skill name from the list.")] string name)
{
    var lines = File.ReadAllLines(Path.Combine(Find(name).Folder, "SKILL.md"));
    return string.Join('\n', lines.Skip(1).SkipWhile(l => l != "---").Skip(1)).Trim();
}
```

Є ще третій метод, `ReadSkillFile`, для файлів поруч. Він перевіряє, що шлях не веде за межі теки skill, інакше через `../../` модель прочитає що завгодно.

Подивитися, що й коли потрапляє в контекст, можна без моделі:

```bash
git clone https://github.com/TarasKovalenko/taraskovalenko.github.io.git
cd taraskovalenko.github.io/examples/agent-skills-dotnet

dotnet run --project src/SkillHarness
```

```text
Always in the prompt:    267 chars
Loaded on request:       430 chars, SKILL.md
Loaded if needed:        350 chars, money-rules.md
```

З `-- --ollama` те саме піде на локальну `qwen3:8b`. І тут уже веселіше. З другим описом вона відкрила skill у двох запусках із п'яти, з третім, найкращим для Haiku, у жодному. Тож опис варто перевіряти на тій моделі, якою ви користуєтеся.

Без skill рев'ю, до речі, виходило непогане: округлення вона помічала. А от в обох запусках, де skill відкрила, відповіла `READY`, проблем немає. Файл `money-rules.md` при цьому не читала, що не завадило їй в одному з них написати, ніби зміна "відповідає правилам для грошей".

Я додав прапорець `--by-hand`: harness сам кладе текст skill у запит, приблизно як `/review-change`. Файл із правилами вона однаково не відкрила в жодному з трьох запусків. Зате в одному послалася на правило про назви методів, якого в нас немає.

Тоді я переніс правила прямо в `SKILL.md`. Усі три рази модель знайшла і округлення, і брак тесту на 25 гривень. Щоправда, кожен звіт починався з `READY`, а далі йшов список проблем. Знайомий стиль рев'ю, але мерджити я б не поспішав.

Тож для маленької моделі я тримав би все в одному файлі й викликав skill вручну.

## Де skill не допоможе

Skill лишається проханням. Модель може його не відкрити або пропустити пункт. Якщо правило не можна порушувати ніколи, йому місце в [hook](/posts/agent-hooks/){:target="_blank" rel="noopener"} або в тесті. Ліміт у сто балів, до речі, теж краще перевіряти тестом, а skill нехай нагадає його написати.

Для skill, який щось робить назовні, наприклад викочує реліз, додайте `disable-model-invocation: true`. Тоді [запустити його зможете тільки ви](https://code.claude.com/docs/en/skills#control-who-invokes-a-skill){:target="_blank" rel="noopener"}. Не хочеться, щоб агент пішов у продакшн, бо йому здалося, що код готовий.

І обережно з чужими. Skill - це не лише текст. У Claude Code він може [дозволити собі інструменти](https://code.claude.com/docs/en/skills#pre-approve-tools-for-a-skill){:target="_blank" rel="noopener"} через `allowed-tools`, і для `claude -p` це діє навіть у теці, якій ви не казали "довіряю". Ще він може [виконати команду](https://code.claude.com/docs/en/skills#inject-dynamic-context){:target="_blank" rel="noopener"} під час завантаження, до того, як модель щось прочитає. Правила дозволів її перевірять, а от `PreToolUse` для неї не спрацьовує, тож наш вахтер із минулої статті її не побачить. Для таких команд є окрема подія, `PreSkillShellCommand`, вона [потребує версії 2.1.332](https://code.claude.com/docs/en/hooks#preskillshellcommand){:target="_blank" rel="noopener"} або новішої. Тож чужий `SKILL.md` варто прочитати очима, він зазвичай короткий.

## А в Codex?

Формат той самий, але [тека інша](https://learn.chatgpt.com/docs/build-skills#where-to-save-skills){:target="_blank" rel="noopener"}: `.agents/skills` замість `.claude/skills`. Викликати вручну можна через `$review-change`.

І є важлива відмінність. Починаючи з версії 0.176.0, Codex CLI [за замовчуванням не показує моделі описи](https://learn.chatgpt.com/docs/build-skills#skill-descriptions-in-codex-cli){:target="_blank" rel="noopener"}, лише назви та шляхи. Тобто вся наша таблиця вище там не працює, і вирішує назва. `review-change` ще зрозуміло, а от `helper` чи `utils` уже ні. Описи можна повернути налаштуванням `omit_skill_descriptions = false` у секції `[features]` файлу `~/.codex/config.toml`.

## Висновок

Якщо ви вдруге вставляєте в чат ту саму інструкцію, зробіть із неї skill. Половину часу витратьте на текст, а другу на один рядок опису. Потім відкрийте нову сесію, попросіть звичайними словами й подивіться, чи агент його взяв.

А коробку "Різне" все-таки розберіть. Там кабель.

Skill, правила, harness і тести лежать у [репозиторії](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/agent-skills-dotnet){:target="_blank" rel="noopener"}.

## Джерела та подальше читання

- [Claude Code: skills](https://code.claude.com/docs/en/skills){:target="_blank" rel="noopener"}
- [Agent Skills: специфікація формату](https://agentskills.io/specification){:target="_blank" rel="noopener"}
- [Anthropic: як писати skills](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices){:target="_blank" rel="noopener"}
- [Codex: skills](https://learn.chatgpt.com/docs/build-skills){:target="_blank" rel="noopener"}
- [Робочий приклад: skill і harness на C#](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/agent-skills-dotnet){:target="_blank" rel="noopener"}
- [Просити чи змусити: hooks для AI-агента](/posts/agent-hooks/){:target="_blank" rel="noopener"}
- [Модель без рук: що таке harness](/posts/what-is-harness/){:target="_blank" rel="noopener"}
