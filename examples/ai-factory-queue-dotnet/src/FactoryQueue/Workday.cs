namespace FactoryQueue;

/// <param name="Agents">How many agents work at the same time.</param>
/// <param name="TaskMinutes">How long one agent works on one task.</param>
/// <param name="ReviewMinutes">How long one person looks at one pull request.</param>
/// <param name="ReviewEvery">1: a person looks at every pull request, 2: at every second one, and so on.</param>
public sealed record Plan(int Agents, int TaskMinutes, int ReviewMinutes, int ReviewEvery = 1);

public sealed record DayResult(int Made, int Merged, int Waiting);

/// <summary>One working day, one reviewer. Agents never wait for the reviewer, they just take the next task.</summary>
public static class Workday
{
    public const int Minutes = 8 * 60;

    public static DayResult Run(Plan plan)
    {
        var made = 0;
        var merged = 0;
        var reviewerFreeAt = 0;

        for (var ready = plan.TaskMinutes; ready <= Minutes; ready += plan.TaskMinutes)
        {
            for (var agent = 0; agent < plan.Agents; agent++)
            {
                made++;
                if (made % plan.ReviewEvery != 0)
                {
                    merged++;
                    continue;
                }

                var end = Math.Max(ready, reviewerFreeAt) + plan.ReviewMinutes;
                if (end > Minutes)
                {
                    continue; // Stays in the queue until tomorrow.
                }

                reviewerFreeAt = end;
                merged++;
            }
        }

        return new(made, merged, made - merged);
    }
}
