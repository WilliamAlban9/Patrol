using Google.OrTools.LinearSolver;

namespace Patrol.Scheduling;

/// <summary>
/// Coverage variables and the constraints shared by every linear program of the model: (2) exact contracted rounds,
/// (3) slot capacity, (4) at most one round per client and shift, and (5) 0 &lt;= c_ij &lt;= 1.
/// Each solver adds its own objective and its own loss constraints on top.
/// </summary>
internal sealed class CoverageModel : IDisposable
{
    private readonly SchedulingProblem problem;

    private CoverageModel(SchedulingProblem problem, Solver solver, Variable[,] coverage)
    {
        this.problem = problem;
        Solver = solver;
        Coverage = coverage;
    }

    public Solver Solver { get; }

    public Variable[,] Coverage { get; }

    public static CoverageModel Create(SchedulingProblem problem)
    {
        var clients = problem.Clients;
        var slots = problem.Slots;

        var solver = Solver.CreateSolver("GLOP")
            ?? throw new InvalidOperationException("The GLOP solver is not available.");

        // (5) 0 <= c_ij <= 1
        var coverage = new Variable[clients.Count, slots.Count];
        for (var i = 0; i < clients.Count; i++)
        {
            for (var j = 0; j < slots.Count; j++)
            {
                coverage[i, j] = solver.MakeNumVar(0.0, 1.0, $"c_{i}_{j}");
            }
        }

        // (2) Σ_j c_ij = n_i: contracted rounds are an exact number, not an upper bound.
        for (var i = 0; i < clients.Count; i++)
        {
            var rounds = clients[i].ContractedRounds;
            var constraint = solver.MakeConstraint(rounds, rounds, $"rounds_{i}");
            for (var j = 0; j < slots.Count; j++)
            {
                constraint.SetCoefficient(coverage[i, j], 1.0);
            }
        }

        // (3) Σ_i c_ij <= m_j
        for (var j = 0; j < slots.Count; j++)
        {
            var constraint = solver.MakeConstraint(0.0, slots[j].Capacity, $"capacity_{j}");
            for (var i = 0; i < clients.Count; i++)
            {
                constraint.SetCoefficient(coverage[i, j], 1.0);
            }
        }

        // (4) at most one round per client and 24-hour shift
        var shifts = slots.Select((slot, index) => (slot.ShiftIndex, index)).GroupBy(s => s.ShiftIndex).ToList();
        for (var i = 0; i < clients.Count; i++)
        {
            foreach (var shift in shifts)
            {
                var constraint = solver.MakeConstraint(0.0, 1.0, $"shift_{i}_{shift.Key}");
                foreach (var (_, j) in shift)
                {
                    constraint.SetCoefficient(coverage[i, j], 1.0);
                }
            }
        }

        return new CoverageModel(problem, solver, coverage);
    }

    public double[,] Values()
    {
        var values = new double[problem.Clients.Count, problem.Slots.Count];
        for (var i = 0; i < problem.Clients.Count; i++)
        {
            for (var j = 0; j < problem.Slots.Count; j++)
            {
                values[i, j] = Coverage[i, j].SolutionValue();
            }
        }

        return values;
    }

    public void Dispose() => Solver.Dispose();
}
