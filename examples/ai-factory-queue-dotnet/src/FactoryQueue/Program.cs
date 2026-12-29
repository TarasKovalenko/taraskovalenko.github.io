using System.Globalization;
using FactoryQueue;

// dotnet run --project src/FactoryQueue [task minutes] [review minutes]
var taskMinutes = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 60;
var reviewMinutes = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 20;

Console.WriteLine($"One day, one reviewer. A task takes {taskMinutes} min, a review {reviewMinutes} min.");
Print("A person looks at everything", 1, reviewMinutes);
Print("Reviews are twice as short", 1, Math.Max(1, reviewMinutes / 2));
Print("A person looks at every second one", 2, reviewMinutes);

void Print(string title, int reviewEvery, int minutes)
{
    Console.WriteLine($"\n{title}\nagents  made  merged  waiting");
    foreach (var agents in (int[])[1, 3, 5, 10])
    {
        var day = Workday.Run(new(agents, taskMinutes, minutes, reviewEvery));
        Console.WriteLine($"{agents,6}  {day.Made,4}  {day.Merged,6}  {day.Waiting,7}");
    }
}
