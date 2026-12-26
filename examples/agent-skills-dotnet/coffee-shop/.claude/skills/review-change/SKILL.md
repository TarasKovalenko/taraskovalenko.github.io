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
