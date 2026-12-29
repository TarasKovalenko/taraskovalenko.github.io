# The review queue of an AI factory (.NET 10)

A runnable companion project for the article **Two Factories With One Name: What an AI Factory Is**.

A small model of one working day: several agents make pull requests, one person reviews them. There is no AI
in it, and the numbers are inputs you choose, not measurements.

```bash
dotnet run --project src/FactoryQueue          # a task takes 60 minutes, a review 20
dotnet run --project src/FactoryQueue 30 15    # your own numbers
dotnet test FactoryQueue.slnx
```

What the model leaves out: failed tasks, repairs, merge conflicts, lunch.
