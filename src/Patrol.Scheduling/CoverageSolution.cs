namespace Patrol.Scheduling;

/// <summary>
/// Result of the model for one supervisor and one week: coverage probabilities, deficit and diagnostic,
/// or the reason why the solver gave no answer.
/// </summary>
public sealed class CoverageSolution
{
    private CoverageSolution(
        bool isFeasible,
        double maxLoss,
        double[,] coverage,
        double[] deficit,
        int stages,
        double tolerance,
        IReadOnlyList<int> saturatedShifts,
        string status)
    {
        IsFeasible = isFeasible;
        MaxLoss = maxLoss;
        Coverage = coverage;
        Deficit = deficit;
        Stages = stages;
        Tolerance = tolerance;
        SaturatedShifts = saturatedShifts;
        Status = status;
    }

    public bool IsFeasible { get; }

    /// <summary>Largest expected loss an attacker can cause (z of the first stage), the value the model minimises.</summary>
    public double MaxLoss { get; }

    /// <summary>Probability of covering each (client, slot) pair (p_it), indexed by position.</summary>
    public double[,] Coverage { get; }

    /// <summary>Rounds of each client that the schedule does not cover (s_i), indexed by position.</summary>
    public double[] Deficit { get; }

    /// <summary>Minimum total deficit (S*). Zero means a strict schedule exists.</summary>
    public double TotalDeficit => Deficit.Sum();

    /// <summary>
    /// A strict schedule covers every contracted round. Otherwise the schedule is elastic: it shows the missing
    /// rounds per client and can only be published with the explicit approval of the administrator.
    /// </summary>
    public bool IsStrict => TotalDeficit <= Tolerance * Math.Max(1, Deficit.Length);

    /// <summary>Linear programs solved to fix every loss level (1 for the basic minimax).</summary>
    public int Stages { get; }

    /// <summary>Numerical tolerance used to compare losses and dual values.</summary>
    public double Tolerance { get; }

    /// <summary>Shifts whose capacity is fully used, reported as part of the diagnostic.</summary>
    public IReadOnlyList<int> SaturatedShifts { get; }

    /// <summary>Status reported by the solver.</summary>
    public string Status { get; }

    /// <summary>
    /// Deficits below this value are rounding noise of the solver (the total deficit is allowed to exceed S* by the
    /// tolerance) and are reported as zero.
    /// </summary>
    public const double DeficitNoise = 1e-4;

    public static CoverageSolution Feasible(
        SchedulingProblem problem, double maxLoss, double[,] coverage, double[] deficit, int stages, double tolerance)
    {
        var cleanDeficit = deficit.Select(value => value < DeficitNoise ? 0.0 : value).ToArray();
        return new(true, maxLoss, coverage, cleanDeficit, stages, tolerance, FindSaturatedShifts(problem, coverage, tolerance), "OPTIMAL");
    }

    public static CoverageSolution Infeasible(string status) =>
        new(false, double.NaN, new double[0, 0], [], 0, 0, [], status);

    private static List<int> FindSaturatedShifts(SchedulingProblem problem, double[,] coverage, double tolerance)
    {
        var saturated = new List<int>();
        foreach (var shift in problem.Slots.Select((slot, index) => (slot, index)).GroupBy(s => s.slot.ShiftIndex))
        {
            var capacity = shift.Sum(s => s.slot.Capacity);
            var used = shift.Sum(s => Enumerable.Range(0, problem.Clients.Count).Sum(i => coverage[i, s.index]));
            if (capacity > 0 && used >= capacity - tolerance * Math.Max(1, problem.Clients.Count))
            {
                saturated.Add(shift.Key);
            }
        }

        return saturated;
    }
}
