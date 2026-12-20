using System.Diagnostics;
using Patrol.Scheduling;

/// <summary>
/// Describes the two synthetic scenarios (120 and 80 clients) and checks, for a week of 4 and a week of 3 service
/// shifts, that the model gives a strict schedule and that the fixed schedule meets C1 and C2.
/// </summary>
internal static class ScenarioReport
{
    public static void Run(int seed)
    {
        foreach (var size in new[] { 120, 80 })
        {
            var scenario = ScenarioGenerator.Create(size, seed);
            Console.WriteLine($"=== Scenario of {size} clients · seed {seed} ===");
            Console.WriteLine(
                $"Stay {Scenario.Times.StayMinutes} min · travel {Scenario.Times.TravelMinutes} min (company, upper end of 8-10) · "
                + $"{scenario.Slots.Count} slots of one hour · rotation 24 × 24 from {Scenario.FirstMonday:yyyy-MM-dd}");
            Console.WriteLine("Risk      " + Count(scenario, c => c.Risk.ToString()));
            Console.WriteLine("Type      " + Count(scenario, c => c.Kind.ToString()));
            Console.WriteLine("Zone      " + Count(scenario, c => c.Zone.ToString()));
            Console.WriteLine($"Rounds    {scenario.Clients.Sum(c => c.ContractedRounds)} per week");

            var hourOf = FixedSchedule.AssignHours(scenario);
            var lastHour = scenario.Slots.First(s => s.TimeSlotId == hourOf.Max()).StartTime;
            Console.WriteLine($"Fixed schedule: route from 08:00 to the slot of {lastHour:HH\\:mm}");

            for (var week = 0; week < 2; week++)
            {
                var slots = scenario.BuildWeek(week);
                var shifts = slots.Select(s => s.ShiftIndex).Distinct().Count();
                var places = slots.Sum(s => s.Capacity);
                Console.WriteLine();
                Console.WriteLine(
                    $"Week {week + 1} ({Scenario.FirstMonday.AddDays(7 * week):yyyy-MM-dd}): {shifts} shifts · "
                    + $"{slots.Count} slots · capacity {slots[0].Capacity} per slot · {places} places");

                var fixedCheck = ScheduleChecks.Check(scenario, slots, FixedSchedule.Build(scenario, slots, hourOf));
                Console.WriteLine($"  Fixed    {Describe(fixedCheck)}");

                var watch = Stopwatch.StartNew();
                var problem = scenario.CreateProblem(slots);
                var solution = LexicographicSolver.Solve(problem);
                var seconds = watch.Elapsed.TotalSeconds;
                if (!solution.IsFeasible)
                {
                    Console.WriteLine($"  Model    no solution: {solution.Status}");
                    continue;
                }

                var drawn = ScheduleSampler.Sample(problem, solution, seed: week + 1);
                Console.WriteLine(
                    $"  Model    {(solution.IsStrict ? "strict" : $"elastic, deficit {solution.TotalDeficit:F2}")} · "
                    + $"z = {solution.MaxLoss:F4} · stages {solution.Stages} · {seconds:F1} s · "
                    + $"drawn week {Describe(ScheduleChecks.Check(scenario, slots, drawn))}");
            }

            Console.WriteLine();
        }
    }

    private static string Count(Scenario scenario, Func<SimClient, string> key) =>
        string.Join("  ", scenario.Clients.GroupBy(key).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}"));

    private static string Describe(CheckResult check) =>
        check.IsValid
            ? "valid (C1 and C2)"
            : $"INVALID: exact rounds {check.ExactRounds}, capacity {check.WithinCapacity}, one per shift {check.OnePerShift}";
}
