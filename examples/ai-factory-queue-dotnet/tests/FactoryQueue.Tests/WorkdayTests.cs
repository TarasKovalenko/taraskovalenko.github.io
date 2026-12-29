using Xunit;

namespace FactoryQueue.Tests;

public class WorkdayTests
{
    [Fact]
    public void OneAgentDoesNotKeepTheReviewerBusy()
    {
        var day = Workday.Run(new(Agents: 1, TaskMinutes: 60, ReviewMinutes: 20));

        // The last pull request is ready exactly at the end of the day.
        Assert.Equal(new DayResult(Made: 8, Merged: 7, Waiting: 1), day);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(10)]
    public void OneReviewerMergesTheSameHoweverManyAgentsThereAre(int agents) =>
        Assert.Equal(21, Workday.Run(new(agents, TaskMinutes: 60, ReviewMinutes: 20)).Merged);

    [Fact]
    public void ShorterReviewsHelpMoreThanMoreAgents()
    {
        var moreAgents = Workday.Run(new(Agents: 10, TaskMinutes: 60, ReviewMinutes: 20));
        var shorterReviews = Workday.Run(new(Agents: 5, TaskMinutes: 60, ReviewMinutes: 10));

        Assert.True(shorterReviews.Merged > moreAgents.Merged);
    }

    [Fact]
    public void EveryPullRequestIsMergedOrWaiting()
    {
        var day = Workday.Run(new(Agents: 7, TaskMinutes: 45, ReviewMinutes: 25, ReviewEvery: 3));

        Assert.Equal(day.Made, day.Merged + day.Waiting);
    }
}
