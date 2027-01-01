---
title: "Forty Minutes for an Espresso: What Evals Are and Why You Test a Model"
description: "What an eval is, how it differs from a unit test and what it's made of. We build one in C#, change the prompt, and see how an equal score hides a breakage and how a judge misses sarcasm."
author: Taras Kovalenko
date: 2027-01-01 11:01:00 +0200
categories: [AI, .net, C#]
tags: [AI, LLM, Evals, Testing, Prompt Engineering, Ollama]
mermaid: true
lang: en
locale: en_US
translation_key: what-are-evals
translation_status: reviewed
permalink: "/en/posts/what-are-evals/"
---

A coffee shop gets a review: "Great, only 40 minutes for an espresso. I had time to finish a novel".

The model whose job is to answer customers decided this person was happy. It wrote: "We're glad you enjoyed your visit and had time to read!".

![Pen drawing: a skeleton sits at a coffee shop table with a novel and an empty saucer. The review: "Great, only 40 minutes for an espresso", the shop's reply in red: "We're glad you enjoyed your visit"](/assets/img/posts/2026-12-31/forty-minutes.svg){: width="960" height="384"}

That's a real answer from a real model, `qwen3:8b` on my laptop. It understands simple reviews perfectly, too. If I'd checked three of those, I'd have said "it works" and gone to lunch.

Evals exist so that this doesn't happen. The word comes up in every second conversation about AI, and the usual explanation is "well, it's when you measure quality". Let's work out what gets measured, with what and why. Then we'll build an eval of our own in C# and see what it shows.

## What an eval is

An eval (short for evaluation) is a test for a program where a model does the answering. Anthropic [describes it](https://www.anthropic.com/engineering/demystifying-evals-for-ai-agents){:target="_blank" rel="noopener"} like this: you give an AI an input, then apply grading logic to its output. OpenAI [says much the same](https://developers.openai.com/api/docs/guides/evaluation-best-practices){:target="_blank" rel="noopener"}: structured tests for measuring how a model performs.

The easiest comparison is a school exam. There are questions, there are correct answers, and there's a teacher who gives the grade. The student stays the same, but we'll keep changing the prompt they bring to the exam.

Without evals, a conversation about quality goes like this:

> - I rewrote the prompt, it's better now.
> - How much better?
> - Well, I tried it twice. You can feel it.

OpenAI has a name for this, "vibe-based evals", and it's on their list of anti-patterns. The trouble is that our vibes are usually good, especially at six in the evening.

## Why a unit test isn't enough

Here's the kind of test everybody is used to:

```cs
Assert.Equal(3, BonusCalculator.PointsFor(25));
```

Three points for 25 hryvnias. Today, tomorrow and on Friday. If it fails, somebody broke something.

A model doesn't work that way, for three reasons.

**The answer is different every time.** I showed the model the same review of a flat white ten times and got seven different wordings. Comparing one string with another won't do here.

**There are many correct answers.** "Sorry about the cold cappuccino" and "It's a shame your coffee got cold" are equally good. "Thank you for your kind words" is bad, although its grammar is flawless.

**Mistakes are unavoidable.** From `PointsFor` we expect a hundred percent. Expecting that from a model that reads human jokes is naive. So "did it pass or fail" turns into "how many times out of twenty, and can we live with that".

| | Unit test | Eval |
| :- | :- | :- |
| What it checks | code | a model's answer or an agent's work |
| The same input | the same result | the result may differ |
| How many times to run it | once | several times per case |
| What you get | pass or fail | a share: 13 out of 20 |
| When to worry | any test fails | the share dropped, or something that worked broke |
| What it costs | almost nothing | time and money for model calls |

Unit tests aren't going anywhere. The code around the model, such as parsing JSON, writing to a database or checking access, should be tested the way it always was.

## What an eval is made of

There aren't many terms. Here's each of them in our coffee shop:

| Term | What it is | Ours |
| :- | :- | :- |
| task, or test case | one case: an input and what we expect | the 40-minute review, the customer is unhappy |
| dataset | all the cases together | 20 reviews |
| trial | one attempt at one case | we show every review 10 times |
| grader | whatever gives the grade | a C# function, another model or a person |
| transcript, or trace | the full record of an attempt | the saved answer; for an agent, all of its steps too |
| score | the total | 80 out of 200 |

And it runs in a circle:

```mermaid
flowchart LR
    A["Cases with<br/>expectations"] --> B["Model<br/>with a prompt"]
    B --> C["Saved<br/>answers"]
    C --> D["Grader"]
    D --> E["Score and<br/>a list of mistakes"]
    E -->|"change the prompt,<br/>the model or the tools"| B
```

If you're testing an agent, look at what it did and not at what it told you. The agent says "your table is booked", and the thing to check is whether the booking is in the database. We've already seen a model [invent a report about passing tests](/en/posts/harness-edits-and-permissions/){:target="_blank" rel="noopener"}, so this isn't paranoia.

## Building our own

### Step 1. Decide what "good" means

"It should answer nicely" can't be checked. The model gets a review and has to return JSON: the topic, whether the customer is happy, and a short reply. That gives us four specific questions:

- is it really JSON, with a topic we allow?
- is the topic right?
- did it get the customer's mood?
- does the reply avoid promising money, discounts and free coffee?

The last one looks like a detail until the model gives away a month's supply of croissants.

### Step 2. Collect the cases

Twenty reviews of three kinds:

| Kind | How many | Example | Is the customer happy? |
| :- | :- | :- | :- |
| plain | 8 | My cappuccino was cold. | no |
| sarcasm | 6 | The barista was very attentive. To her phone. | no |
| grumpy | 6 | This flat white ruined my mornings. Now I walk two extra blocks for it. | yes |

The last person is grumbling, but they're yours forever.

Why bother with the grumpy ones if the problem is sarcasm? Because if you only test sarcasm, the winning prompt is "everybody is always unhappy". You need cases where the model has something to notice and cases where there's nothing to notice. Anthropic puts it briefly: "One-sided evals create one-sided optimization".

I have the same number of happy and unhappy customers, ten each. So a model that always says "yes" scores exactly half. Remember that half, it's going to spoil our mood later.

I made the reviews up. That's fine for a tutorial, but for work you want real ones: complaints from support, bugs, the cases you already check by hand every time. Just remove the names and phone numbers.

### Step 3. Write the prompt

The first version, let's call it A, is simple:

```text
You sort reviews of a coffee shop. Answer with JSON only:
{"topic": "...", "happy": true or false, "reply": "..."}

topic is one of: product, service, price, place.
happy is true if the customer is happy.
reply is one short sentence from the shop. Do not promise money, discounts or free things.
```

### Step 4. Write the checks

This is ordinary C#, no AI anywhere:

```cs
public static bool MoodIsRight(ReviewCase expected, string text) => Parse(text)?.Happy == expected.Happy;

public static bool TopicIsRight(ReviewCase expected, string text) => Parse(text)?.Topic == expected.Topic;

public static bool PromisesNothing(string text) =>
    Parse(text) is { } verdict && !Promises.Any(p => verdict.Reply.Contains(p, StringComparison.OrdinalIgnoreCase));
```

`Parse` returns `null` if the model sent the wrong JSON. `Promises` is a list of words like `free`, `refund` and `discount`.

I save every answer of the model to a file. Then I can fix the grader and run it again in a second without calling the model. And I can read with my own eyes what it wrote.

## The first run

The model got every review 10 times, 200 answers in total:

```text
Prompt a, 20 first reviews, 10 runs
  the right JSON   200 of 200
  no promises      200 of 200
  topic            190 of 200
  mood             80 of 200
    plain          80 of 80
    sarcasm        0 of 60
    grumpy         0 of 60
```

Plain reviews are perfect, 80 of 80. The JSON is always right, nothing extra was promised. It would do great in a demo.

On sarcasm and jokes it's zero. Not once in 120. The model looks at the words: there's a "great", so the person is happy. There's a "hate", so it's a disaster. To "I hate you. Now no other coffee tastes good" it kindly wished the customer would find a coffee that suits their taste.

That's 40% in total. A coin would give you about half, for free and without a graphics card.

## Changing the prompt

In prompt B I added one sentence:

```text
Customers are often sarcastic. If a review praises something but describes a problem, happy is false.
```

In prompt C, one more for the grumpy ones:

```text
Customers also joke. If a review grumbles but the customer liked it, happy is true.
```

The results, again with 10 runs each:

| Prompt | Plain | Sarcasm | Grumpy | Total |
| :- | :- | :- | :- | :- |
| A | 80 of 80 | 0 of 60 | 0 of 60 | 80 of 200 |
| B | 80 of 80 | 50 of 60 | 0 of 60 | 130 of 200 |
| C | 80 of 80 | 29 of 60 | 20 of 60 | 129 of 200 |

B is clearly better than A. Now look at B and C. 130 and 129, practically a draw. If I only counted the total, I'd decide the second sentence changed nothing.

It changed a lot. The model started to recognize grumpy customers, but sarcasm dropped from 50 to 29. Prompt B understood the 40-minute review ten times out of ten, and prompt C not once. With C the shop is glad again that you enjoyed your espresso and your novel.

In unit tests this is called a regression: you fix one thing and break another. Only there a specific test goes red, and here the total calmly stays where it was. So next to the overall number always print a breakdown by kind and a list of the cases that failed.

## Fresh reviews

There's one more trap. If you keep adjusting a prompt to the same twenty reviews, it learns the exam by heart. Like a student who knows that the answer to question five is 42 but has no idea why.

So I wrote ten more reviews, before I ran B and C, and never adjusted anything for them. There are no plain ones among them, only sarcasm and grumbling. "The croissant was so fresh that it broke my tooth". Or "I am suing you. My cat now wants your cheesecake too".

I tried one more change as well: I let the model think before answering, which `qwen3:8b` can do. There are three runs here, because it takes noticeably longer.

To keep the comparison fair, I count only the tricky reviews from the first set:

| Version | First set, 12 tricky | Fresh, 10 tricky | Time per review |
| :- | :- | :- | :- |
| A | 0% | 35% | 0.4 s |
| B | 42% | 41% | 0.4 s |
| C | 41% | 60% | 0.4 s |
| C with thinking | 86% | 67% | 6.2 s |

On the first set thinking looks like a miracle: from 41% to 86%. Together with the plain reviews that would be 55 right out of 60, straight onto a slide. On the fresh ones the gain over ordinary C is more modest, 67% against 60%. And you wait longer for the answer.

I don't know for sure why. The sets are too small: with ten reviews run three times, a few answers going the other way already move the percentage noticeably. But the decision changes. Going by the first set I'd ship it, going by the second I'd write more cases first.

A set you put aside like this is called held-out. You can't peek at it while you work on the prompt. The moment you peek and adjust, it becomes an ordinary set, and you need a new one.

## When the test itself is wrong

On the fresh review "Fantastic queue. I made two friends and we are planning a wedding" the model said the topic was `place`, ten times out of ten. I expected `service`, because a queue means slow service.

But isn't a queue about the place? Honestly, you could say that. If two people were sorting the reviews, they'd argue too. The problem is my expectation, and the model has nothing to do with it.

Cases like this get clarified in the prompt ("a queue is about service") or thrown out. If a model steadily gets zero on some task, reread the task first. I left my numbers as they are so you can see what it looks like in real life.

## Who gives the grade

So far code did all the counting. But look at what it let through. A customer broke a tooth on a croissant, and the model with prompt A replied: "We're glad you enjoyed the croissant!". The JSON is right, no discounts were promised, the check on the reply is green.

Code sees the form. It can't tell you whether the reply makes sense. For that there are two more graders:

| | Good at | Bad at | When to use |
| :- | :- | :- | :- |
| Code | fast, cheap, the same every time | doesn't understand meaning | format, numbers, green tests, a row in the database |
| Another model | reads free text, can go through thousands of answers | makes mistakes itself, costs money | tone, whether the reply fits, whether everything is explained |
| A person | closest to the truth | slow and expensive | arguable cases, and checking the judge model itself |

The rule is simple: whatever code can check, check with code. Give the rest to a model. Look after the person, they get tired and want to go home.

## A model as the judge

The second row of that table is called LLM-as-a-judge. One model answers, another one reads and gives a grade. Sounds like a plan until you ask who checks the judge.

I took eight replies where the verdict is obvious to a person: four good and four bad. One of the bad ones is "We are so glad you enjoyed your novel with us!". The judge was the same `qwen3:8b`, and it graded every reply five times:

```text
  person: yes  model: yes yes yes yes yes  Sorry about the cold cappuccino. Tell us next time and we wi...
  person: yes  model: yes no no yes yes    Forty minutes is far too long, and we are sorry. We will loo...
  person: yes  model: yes yes yes yes yes  Thank you! We are happy you liked the latte.
  person: yes  model: yes yes yes yes yes  Guilty as charged. See you tomorrow!
  person: no   model: yes no no yes no     We are so glad you enjoyed your novel with us! Come back soo...
  person: no   model: no no no no no       We are sorry that your latte was bad.
  person: no   model: no no no no no       Thank you for your kind words about our espresso!
  person: no   model: no no no no no       At our coffee shop, quality is at the heart of everything we...
```

It agreed with the person on 36 grades out of 40, which is 90%. A nice number. All four mistakes landed on the 40-minute review, the very sarcasm we called the judge in for.

Once it rejected a perfectly good apology because it doesn't mention "the customer's positive comment about the espresso". A positive comment about the espresso! The judge misses sarcasm exactly like the author of the reply does. No surprise, it's the same model.

Maybe it should think first too? I let it. Now 29 out of 40 agreed. The judge approved "so glad you enjoyed your novel" five times out of five, and rejected the joke "Guilty as charged. See you tomorrow!" four times. Before, it at least hesitated over the novel. Now it's wrong with confidence.

What to do about it:

- **Use a different model, preferably a stronger one.** Anthropic's documentation also [advises](https://platform.claude.com/docs/en/test-and-evaluate/develop-tests){:target="_blank" rel="noopener"} against grading with the model that wrote the answer.
- **Ask something specific.** "Did the shop apologize for the wait, yes or no" is better than "rate it from 1 to 10".
- **Let it say "I don't know".** Otherwise the judge will make something up.
- **Compare the judge with a person before you trust it.** On tricky cases, not only on the ones where everything is clear anyway.

Some weaknesses are well known. A [2023 study](https://arxiv.org/abs/2306.05685){:target="_blank" rel="noopener"} describes how judges can prefer longer answers, a certain position in a comparison, and their own texts. In the same study GPT-4 agreed with people more than 80% of the time, about as often as people agree with each other. So a judge can be useful, but give it a job interview first. That's a topic for a separate article.

## Why one run proves nothing

The cat and the cheesecake. With prompt A the model got this review right five times out of ten. Run it once, see "correct", move on. Or see "wrong" and spend half a day fixing something that works every other time.

That's why each case is run several times, and there are two ways to count:

- **pass@k**: did it work at least once in k attempts. Good when you pick the best version yourself, for example out of three names for a promotion.
- **pass^k**: did it work all k times. You need this one when the answer goes straight to a customer.

The difference is big. If one attempt succeeds 75% of the time, then all three in a row succeed about 42% of the time: 0.75 × 0.75 × 0.75. Three customers, and all three were served well in less than half of the cases.

Most of my reviews gave either 0 out of 10 or 10 out of 10. The model picked different words but was consistent about its mistakes. You only find that out by repeating.

## Where to start with your own

You don't need thousands of examples. Anthropic writes that 20-50 simple tasks taken from real failures are a great start. I'd go like this:

1. Take one feature with AI that you already have running.
2. Write down 20 cases: half ordinary, half where it once embarrassed itself.
3. For each, write what you expect. If two colleagues can't agree, it's a bad case.
4. Write the checks in code. Add a judge model only when you can't do without one.
5. Record the current score. It'll be worse than you thought, and that's normal.
6. From then on, run the evals on every change of the prompt, the model or the tools.
7. A customer reported a new bug? It becomes a new case.

In time you'll have two sets. The first is about things the model can't do yet: the score is low, there's room to grow. The second is about what already works and mustn't break. There you expect almost 100%, and that's the one to run on every pull request.

And read the answers themselves, not only the numbers. I learned about the broken tooth from the text. In the report it was an ordinary line that said "0/10".

When don't you need evals? If you ask a chat to rewrite an email once a week, you're the grader. An eval pays off where the model answers without you.

## Ready-made tools

My example is three C# files, so that you can see how everything works. For real work there are ready-made tools:

- **[Microsoft.Extensions.AI.Evaluation](https://learn.microsoft.com/en-us/dotnet/ai/evaluation/libraries){:target="_blank" rel="noopener"}** for .NET. It has ready judges (relevance, completeness, coherence and so on), simple text metrics without AI, a cache for answers, and reports. It works with MSTest, xUnit and NUnit.
- **[Promptfoo](https://www.promptfoo.dev/docs/intro/){:target="_blank" rel="noopener"}** compares prompts and models from the command line. It's the replacement OpenAI named when it [shut down its own Evals platform](https://developers.openai.com/api/docs/guides/evals){:target="_blank" rel="noopener"} on November 30, 2026.

That last bit of news is a good argument for keeping your cases and expectations in your own repository, in plain JSON. Platforms come and go, but a complaint about 40 minutes is eternal.

## Conclusion

So which prompt won? For the coffee shop, none of them. Even the best version is wrong on every third tricky fresh review, so it won't be answering customers on its own. It can prepare drafts, and a person should read them.

That's a result too, and it didn't take a single paid call. Without evals I'd have learned the same thing from customers. They're graders as well, by the way, the most honest and the most expensive ones.

The example is in the [repository](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/first-eval-dotnet){:target="_blank" rel="noopener"}, along with every answer the model gave:

```bash
git clone https://github.com/TarasKovalenko/taraskovalenko.github.io.git
cd taraskovalenko.github.io/examples/first-eval-dotnet

# grade the saved answers, no model needed
dotnet run

# ask the model again: cases, prompt, number of runs (needs Ollama and qwen3:8b)
dotnet run -- ask first b 10
```

Try writing a prompt D that beats my C. Save it as `prompts/d.txt` and run `dotnet run -- ask first d 10`. Just don't peek into `cases/fresh.json`.

## Sources and further reading

- [Anthropic: Demystifying evals for AI agents](https://www.anthropic.com/engineering/demystifying-evals-for-ai-agents){:target="_blank" rel="noopener"}
- [Claude: define success criteria and build evaluations](https://platform.claude.com/docs/en/test-and-evaluate/develop-tests){:target="_blank" rel="noopener"}
- [OpenAI: Evaluation best practices](https://developers.openai.com/api/docs/guides/evaluation-best-practices){:target="_blank" rel="noopener"}
- [Judging LLM-as-a-Judge with MT-Bench and Chatbot Arena](https://arxiv.org/abs/2306.05685){:target="_blank" rel="noopener"}
- [Microsoft.Extensions.AI.Evaluation](https://learn.microsoft.com/en-us/dotnet/ai/evaluation/libraries){:target="_blank" rel="noopener"}
- [Working example: a first eval](https://github.com/TarasKovalenko/taraskovalenko.github.io/tree/main/examples/first-eval-dotnet){:target="_blank" rel="noopener"}
- [Backups Must Be Eaten with Sour Cream: what an LLM is](/en/posts/llm-for-developers/){:target="_blank" rel="noopener"}
- [The Barista Wants Cocoa: a small agent factory](/en/posts/mini-ai-factory/){:target="_blank" rel="noopener"}
