namespace Patrol.Scheduling;

/// <summary>Result of the linear program: coverage probabilities, or the reason why there are none.</summary>
public sealed class CoverageSolution
{
    private CoverageSolution(bool isFeasible, double maxLoss, double[,] coverage, int rounds, string status)
    {
        IsFeasible = isFeasible;
        MaxLoss = maxLoss;
        Coverage = coverage;
        Rounds = rounds;
        Status = status;
    }

    public bool IsFeasible { get; }

    /// <summary>Largest expected loss an attacker can cause (d*), the value the model minimises.</summary>
    public double MaxLoss { get; }

    /// <summary>Probability of covering each (client, slot) pair (c_ij), indexed by position.</summary>
    public double[,] Coverage { get; }

    /// <summary>Linear programs needed to fix every loss level (1 for the basic minimax).</summary>
    public int Rounds { get; }

    /// <summary>Status reported by the solver.</summary>
    public string Status { get; }

    public static CoverageSolution Feasible(double maxLoss, double[,] coverage, int rounds) =>
        new(true, maxLoss, coverage, rounds, "OPTIMAL");

    public static CoverageSolution Infeasible(string status) =>
        new(false, double.NaN, new double[0, 0], 0, status);
}
