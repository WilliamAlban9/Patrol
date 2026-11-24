using Patrol.Scheduling;

// Small example that checks the linear program end to end: 5 clients, 2 shifts of 3 slots each.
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
var slots = Enumerable.Range(0, slotNames.Length)
    .Select(j => new SlotInput(j + 1, ShiftIndex: j / 3, Capacity: 2))
    .ToList();

double[] housing = [0.9, 0.5, 0.2];
double[] shop = [0.2, 0.6, 0.9];
var isHousing = new[] { true, false, true, false, true };

var vulnerability = new double[clients.Count, slots.Count];
for (var i = 0; i < clients.Count; i++)
{
    for (var j = 0; j < slots.Count; j++)
    {
        vulnerability[i, j] = (isHousing[i] ? housing : shop)[j % 3];
    }
}

var problem = new SchedulingProblem(clients, slots, vulnerability);

// Before: basic minimax. After: lexicographic minimax. Same d*, but the coverage of the lower-risk
// clients is also spread across slots instead of being left close to a fixed schedule.
Print("Basic minimax", CoverageSolver.SolveMinimax(problem));
Print("Lexicographic minimax", LexicographicSolver.Solve(problem));

void Print(string title, CoverageSolution solution)
{
    Console.WriteLine($"=== {title} ===");
    if (!solution.IsFeasible)
    {
        Console.WriteLine($"No feasible solution: {solution.Status}");
        return;
    }

    Console.WriteLine($"Maximum expected loss d* = {solution.MaxLoss:F4}   (linear programs solved: {solution.Rounds})");
    Console.WriteLine();
    Console.WriteLine("Client".PadRight(10) + string.Concat(slotNames.Select(n => n.PadLeft(11))) + "   Rounds   Max loss");
    for (var i = 0; i < clients.Count; i++)
    {
        var row = Enumerable.Range(0, slots.Count).Select(j => solution.Coverage[i, j]).ToList();
        var maxLoss = Enumerable.Range(0, slots.Count).Max(j => problem.Weight(i, j) * (1 - row[j]));
        Console.WriteLine(
            $"C{clients[i].Id} (r={clients[i].Risk})".PadRight(10)
            + string.Concat(row.Select(c => c.ToString("F3").PadLeft(11)))
            + $"   {row.Sum():F2} / {clients[i].ContractedRounds}"
            + $"   {maxLoss,8:F3}");
    }

    var used = Enumerable.Range(0, slots.Count)
        .Select(j => Enumerable.Range(0, clients.Count).Sum(i => solution.Coverage[i, j]));
    Console.WriteLine("Capacity".PadRight(10) + string.Concat(used.Select((u, j) => $"{u:F2}/{slots[j].Capacity}".PadLeft(11))));
    Console.WriteLine();
}
