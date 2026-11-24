using Patrol.Scheduling;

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
Print("Example 2 · Lexicographic minimax with deficit stage", scarce, LexicographicSolver.Solve(scarce));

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
