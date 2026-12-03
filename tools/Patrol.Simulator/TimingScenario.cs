using System.Diagnostics;
using Patrol.Scheduling;

/// <summary>
/// Measures how long the model takes for one supervisor and one week with 160 clients with rounds (the most
/// demanding case), one-hour slots and the 24 × 24 rotation. The data are synthetic and only serve to check that
/// generating a schedule in the application takes an acceptable time.
/// </summary>
internal static class TimingScenario
{
    private const int ClientCount = 160;
    private const int RoundsPerClient = 3;

    public static void Run()
    {
        var clients = new List<ClientInput>();
        var types = new List<PropertyType>();
        var random = new Random(160);
        for (var i = 0; i < ClientCount; i++)
        {
            clients.Add(new ClientInput(i + 1, Risk: random.Next(1, 6), RoundsPerClient));
            var draw = random.NextDouble();
            types.Add(draw < 0.5 ? PropertyType.Housing : draw < 0.85 ? PropertyType.Shop : PropertyType.Warehouse);
        }

        // 24 company slots of one hour, from 08:00 to 08:00, without reserved minutes.
        var slots = Enumerable.Range(0, 24)
            .Select(h => new SlotDefinition(h + 1, new TimeOnly((8 + h) % 24, 0), new TimeOnly((9 + h) % 24, 0), 0))
            .ToList();

        var monday = new DateOnly(2026, 12, 7);

        // Weeks of 4 and 3 service shifts (the rotation moves by one day each week), with 6 and 10 minutes of travel.
        Measure("4 service shifts, travel 6 min", monday, anchor: monday, travel: 6, clients, types, slots);
        Measure("3 service shifts, travel 6 min", monday, anchor: monday.AddDays(1), travel: 6, clients, types, slots);
        Measure("4 service shifts, travel 10 min", monday, anchor: monday, travel: 10, clients, types, slots);
        Measure("3 service shifts, travel 10 min", monday, anchor: monday.AddDays(1), travel: 10, clients, types, slots);
    }

    private static void Measure(
        string title, DateOnly monday, DateOnly anchor, double travel,
        List<ClientInput> clients, List<PropertyType> types, List<SlotDefinition> slots)
    {
        var pattern = new ShiftPattern(new TimeOnly(8, 0), 24, anchor, ShiftsOn: 1, ShiftsOff: 1);
        var week = WeekPlanner.Build(monday, pattern, slots, new VisitTimes(StayMinutes: 2, TravelMinutes: travel));
        var problem = WeekPlanner.CreateProblem(clients, week, (i, slot) => Vulnerability(types[i], slot));

        var shifts = week.Select(s => s.ShiftIndex).Distinct().Count();
        Console.WriteLine($"=== {title} ===");
        Console.WriteLine($"Shifts {shifts} · slots {week.Count} · capacity per shift {week.Where(s => s.ShiftIndex == week[0].ShiftIndex).Sum(s => s.Capacity)} · pairs {clients.Count * week.Count}");

        var watch = Stopwatch.StartNew();
        var solution = LexicographicSolver.Solve(problem);
        var solveTime = watch.Elapsed;
        if (!solution.IsFeasible)
        {
            Console.WriteLine($"Model: {solution.Status} in {solveTime.TotalSeconds:F1} s");
            Console.WriteLine();
            return;
        }

        watch.Restart();
        var schedule = ScheduleSampler.Sample(problem, solution, seed: 2026);
        var sampleTime = watch.Elapsed;

        Console.WriteLine($"Model: {(solution.IsStrict ? "strict" : $"elastic, deficit {solution.TotalDeficit:F2}")} · z = {solution.MaxLoss:F4} · stages {solution.Stages} · {solveTime.TotalSeconds:F1} s");
        Console.WriteLine($"Draw: {schedule.Rounds.Count} rounds in {sampleTime.TotalMilliseconds:F0} ms");
        Console.WriteLine();
    }

    // Illustrative profiles by hour: housing is exposed while empty (working hours), a shop and a warehouse while
    // closed (night). Warehouses are also exposed during the weekend. Every weight is above 0.
    private static double Vulnerability(PropertyType type, WeekSlot slot)
    {
        var hour = slot.StartsAt.Hour;
        var weekend = slot.IsoDayOfWeek >= 6;
        return type switch
        {
            PropertyType.Housing => hour is >= 8 and < 18 ? 0.9 : hour is >= 18 and < 22 ? 0.5 : 0.3,
            PropertyType.Shop => hour is >= 22 or < 6 ? 0.9 : hour is >= 19 or < 8 ? 0.6 : hour < 10 ? 0.4 : 0.2,
            _ => weekend ? Math.Max(0.8, Warehouse(hour)) : Warehouse(hour),
        };

        static double Warehouse(int hour) => hour is >= 22 or < 6 ? 1.0 : hour is >= 18 or < 8 ? 0.7 : 0.3;
    }

    private enum PropertyType
    {
        Housing,
        Shop,
        Warehouse,
    }
}
