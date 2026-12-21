using Patrol.Scheduling;

// "dotnet run -- timing" (or the argument "timing" in Visual Studio) measures the model with 160 clients
// instead of running the small examples.
if (args.Contains("timing"))
{
    TimingScenario.Run();
    return;
}

// "dotnet run -- scenario" describes the synthetic scenarios of 120 and 80 clients and checks the fixed schedule
// and the model on a week of 4 and a week of 3 service shifts.
if (args.Contains("scenario"))
{
    ScenarioReport.Run(seed: 1);
    return;
}

// "dotnet run -- experiment --out <folder>" runs the operational experiment (52 weeks × 30 repetitions) for the
// scenarios of 120 and 80 clients. Optional: --size 120 to run only one scenario, --reps 2 for a quick check.
if (args.Contains("experiment"))
{
    var output = Option("--out") ?? "results";
    var repetitions = int.Parse(Option("--reps") ?? "30");
    var sizes = Option("--size") is { } size ? [int.Parse(size)] : new[] { 120, 80 };
    foreach (var clientCount in sizes)
    {
        Experiment.Run(clientCount, repetitions, output);
    }

    return;
}

string? Option(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

// Small examples that check the model end to end: 5 clients, 2 shifts of 3 slots each.
// Housing is more exposed during the day (empty); a shop is more exposed at night (closed).
var clients = new List<ClientInput>
{
    new(1, Risk: 5, ContractedRounds: 2),
    new(2, Risk: 4, ContractedRounds: 2),
    new(3, Risk: 3, ContractedRounds: 1),
    new(4, Risk: 2, ContractedRounds: 1),
    new(5, Risk: 1, ContractedRounds: 2),
};

string[] slotNames = ["Mon 08-16", "Mon 16-24", "Mon 00-08", "Wed 08-16", "Wed 16-24", "Wed 00-08"];

double[] housing = [0.9, 0.5, 0.2];
double[] shop = [0.2, 0.6, 0.9];
var isHousing = new[] { true, false, true, false, true };

var vulnerability = new double[clients.Count, slotNames.Length];
for (var i = 0; i < clients.Count; i++)
{
    for (var j = 0; j < slotNames.Length; j++)
    {
        vulnerability[i, j] = (isHousing[i] ? housing : shop)[j % 3];
    }
}

// Example 1: enough capacity (2 per slot, 12 places for 8 rounds). Before and after the lexicographic minimax:
// same maximum loss, but the coverage of the lower-risk clients is also spread across slots.
var enough = Problem(capacity: 2);
Print("Example 1 · Basic minimax", enough, CoverageSolver.SolveMinimax(enough));
Print("Example 1 · Lexicographic minimax", enough, LexicographicSolver.Solve(enough));

// Example 2: not enough capacity (1 per slot, 6 places for 8 rounds). There is no strict schedule: the basic
// minimax has no answer, while the model finds the minimum deficit and an elastic schedule with its diagnostic.
var scarce = Problem(capacity: 1);
Print("Example 2 · Basic minimax", scarce, CoverageSolver.SolveMinimax(scarce));
var scarceSolution = LexicographicSolver.Solve(scarce);
Print("Example 2 · Lexicographic minimax with deficit stage", scarce, scarceSolution);

// Stage 2: draw concrete weekly schedules from the probabilities of example 1.
var enoughSolution = LexicographicSolver.Solve(enough);
PrintSchedule("Example 1 · Schedule drawn with seed 2026", enough, ScheduleSampler.Sample(enough, enoughSolution, seed: 2026));
PrintSchedule("Example 2 · Elastic schedule drawn with seed 2026", scarce, ScheduleSampler.Sample(scarce, scarceSolution, seed: 2026));
CheckSampling(enough, enoughSolution, weeks: 10_000);

void PrintSchedule(string title, SchedulingProblem problem, WeeklySchedule schedule)
{
    Console.WriteLine($"=== {title} ===");
    for (var j = 0; j < problem.Slots.Count; j++)
    {
        var visited = schedule.Rounds.Where(r => r.SlotIndex == j).Select(r => $"C{r.ClientId}");
        Console.WriteLine($"{slotNames[j]}: {string.Join(", ", visited)}");
    }

    Console.WriteLine();
}

// Draws many weeks with consecutive seeds and checks every schedule and the frequency of every pair.
void CheckSampling(SchedulingProblem problem, CoverageSolution solution, int weeks)
{
    var clientCount = problem.Clients.Count;
    var slotCount = problem.Slots.Count;
    var counts = new int[clientCount, slotCount];
    var invalid = 0;

    for (var week = 1; week <= weeks; week++)
    {
        var schedule = ScheduleSampler.Sample(problem, solution, seed: week);
        var roundsOk = Enumerable.Range(0, clientCount)
            .All(i => schedule.RoundsOf(i) == problem.Clients[i].ContractedRounds - (int)Math.Round(solution.Deficit[i]));
        var capacityOk = Enumerable.Range(0, slotCount)
            .All(j => schedule.Rounds.Count(r => r.SlotIndex == j) <= problem.Slots[j].Capacity);
        var shiftOk = schedule.Rounds
            .GroupBy(r => (r.ClientIndex, problem.Slots[r.SlotIndex].ShiftIndex))
            .All(g => g.Count() <= 1);
        if (!roundsOk || !capacityOk || !shiftOk)
        {
            invalid++;
        }

        foreach (var round in schedule.Rounds)
        {
            counts[round.ClientIndex, round.SlotIndex]++;
        }
    }

    // Standardised difference between observed frequency and probability: |f − p| / √(p(1 − p) / N).
    var maxDifference = 0.0;
    var maxZ = 0.0;
    var aboveFour = 0;
    for (var i = 0; i < clientCount; i++)
    {
        for (var j = 0; j < slotCount; j++)
        {
            var p = solution.Coverage[i, j];
            var f = (double)counts[i, j] / weeks;
            maxDifference = Math.Max(maxDifference, Math.Abs(f - p));
            if (p > 1e-6 && p < 1 - 1e-6)
            {
                var z = Math.Abs(f - p) / Math.Sqrt(p * (1 - p) / weeks);
                maxZ = Math.Max(maxZ, z);
                if (z > 4)
                {
                    aboveFour++;
                }
            }
        }
    }

    Console.WriteLine($"=== Sampling check · {weeks:N0} weeks ===");
    Console.WriteLine($"Schedules that break rounds, capacity or one round per shift: {invalid}");
    Console.WriteLine($"Largest |frequency − probability|: {maxDifference:F4}");
    Console.WriteLine($"Largest standardised difference: {maxZ:F2}   pairs above 4: {aboveFour}");
    Console.WriteLine();
    Console.WriteLine("Observed frequencies:");
    for (var i = 0; i < clientCount; i++)
    {
        Console.WriteLine(
            $"C{problem.Clients[i].Id}".PadRight(10)
            + string.Concat(Enumerable.Range(0, slotCount).Select(j => ((double)counts[i, j] / weeks).ToString("F3").PadLeft(11))));
    }

    Console.WriteLine();
}

SchedulingProblem Problem(int capacity) =>
    new(clients,
        Enumerable.Range(0, slotNames.Length).Select(j => new SlotInput(j + 1, ShiftIndex: j / 3, capacity)).ToList(),
        vulnerability);

void Print(string title, SchedulingProblem problem, CoverageSolution solution)
{
    Console.WriteLine($"=== {title} ===");
    if (!solution.IsFeasible)
    {
        Console.WriteLine($"No solution: {solution.Status}");
        Console.WriteLine();
        return;
    }

    Console.WriteLine(
        $"Maximum expected loss z = {solution.MaxLoss:F4}   stages: {solution.Stages}   tolerance: {solution.Tolerance:G}");
    Console.WriteLine(solution.IsStrict
        ? "Strict schedule: every contracted round is covered."
        : $"Elastic schedule: minimum total deficit S* = {solution.TotalDeficit:F2} rounds; requires approval.");
    Console.WriteLine();
    Console.WriteLine("Client".PadRight(10) + string.Concat(slotNames.Select(n => n.PadLeft(11))) + "   Rounds   Deficit   Max loss");
    for (var i = 0; i < clients.Count; i++)
    {
        var row = Enumerable.Range(0, problem.Slots.Count).Select(j => solution.Coverage[i, j]).ToList();
        var maxLoss = Enumerable.Range(0, problem.Slots.Count).Max(j => problem.Weight(i, j) * (1 - row[j]));
        Console.WriteLine(
            $"C{clients[i].Id} (r={clients[i].Risk})".PadRight(10)
            + string.Concat(row.Select(c => c.ToString("F3").PadLeft(11)))
            + $"   {row.Sum():F2} / {clients[i].ContractedRounds}"
            + $"   {solution.Deficit[i],7:F2}"
            + $"   {maxLoss,8:F3}");
    }

    var used = Enumerable.Range(0, problem.Slots.Count)
        .Select(j => Enumerable.Range(0, clients.Count).Sum(i => solution.Coverage[i, j]));
    Console.WriteLine("Capacity".PadRight(10) + string.Concat(used.Select((u, j) => $"{u:F2}/{problem.Slots[j].Capacity}".PadLeft(11))));

    if (!solution.IsStrict)
    {
        var withDeficit = Enumerable.Range(0, clients.Count)
            .Where(i => solution.Deficit[i] > solution.Tolerance)
            .Select(i => $"C{clients[i].Id} ({solution.Deficit[i]:F2})");
        Console.WriteLine();
        Console.WriteLine($"Diagnostic · clients with deficit: {string.Join(", ", withDeficit)}");
        Console.WriteLine($"Diagnostic · saturated shifts: {string.Join(", ", solution.SaturatedShifts.Select(s => $"shift {s + 1}"))}");
    }

    Console.WriteLine();
}
