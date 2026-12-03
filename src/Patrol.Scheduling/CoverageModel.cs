using Google.OrTools.LinearSolver;

namespace Patrol.Scheduling;

/// <summary>
/// Coverage and deficit variables and the constraints shared by every linear program of the model:
/// (2) contracted rounds, Σ_j c_ij + s_i = n_i, where s_i is the deficit of client i; (3) slot capacity;
/// (4) at most one round per client and shift; and (5) 0 &lt;= c_ij &lt;= 1, s_i &gt;= 0.
/// Each solver adds its own objective and its own loss constraints on top.
/// </summary>
internal sealed class CoverageModel : IDisposable
{
    private readonly SchedulingProblem problem;

    private CoverageModel(SchedulingProblem problem, Solver solver, Variable[,] coverage, Variable[] deficit)
    {
        this.problem = problem;
        Solver = solver;
        Coverage = coverage;
        Deficit = deficit;
    }

    public Solver Solver { get; }

    public Variable[,] Coverage { get; }

    /// <summary>Rounds of each client that cannot be scheduled (s_i).</summary>
    public Variable[] Deficit { get; }

    /// <param name="problem">Input of the model.</param>
    /// <param name="allowDeficit">False forces every deficit to zero: only strict schedules are feasible.</param>
    public static CoverageModel Create(SchedulingProblem problem, bool allowDeficit = true)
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

        // (2) Σ_j c_ij + s_i = n_i: the contracted rounds are an exact number; any shortfall is explicit in s_i.
        var deficit = new Variable[clients.Count];
        for (var i = 0; i < clients.Count; i++)
        {
            var rounds = clients[i].ContractedRounds;
            deficit[i] = solver.MakeNumVar(0.0, allowDeficit ? rounds : 0.0, $"s_{i}");
            var constraint = solver.MakeConstraint(rounds, rounds, $"rounds_{i}");
            for (var j = 0; j < slots.Count; j++)
            {
                constraint.SetCoefficient(coverage[i, j], 1.0);
            }

            constraint.SetCoefficient(deficit[i], 1.0);
        }

        // (3) Σ_i c_ij <= m_j (in a grouped problem each entry counts as many clients as its group has)
        for (var j = 0; j < slots.Count; j++)
        {
            var constraint = solver.MakeConstraint(0.0, slots[j].Capacity, $"capacity_{j}");
            for (var i = 0; i < clients.Count; i++)
            {
                constraint.SetCoefficient(coverage[i, j], problem.Multiplicity(i));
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

        return new CoverageModel(problem, solver, coverage, deficit);
    }

    /// <summary>Keeps the total deficit at or below the minimum found in the deficit stage: Σ_i s_i &lt;= S*.</summary>
    public void LimitTotalDeficit(double maximum)
    {
        var constraint = Solver.MakeConstraint(0.0, maximum, "total_deficit");
        for (var i = 0; i < Deficit.Length; i++)
        {
            constraint.SetCoefficient(Deficit[i], problem.Multiplicity(i));
        }
    }

    public double[] DeficitValues() => Deficit.Select(variable => variable.SolutionValue()).ToArray();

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
