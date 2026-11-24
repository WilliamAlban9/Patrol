using Google.OrTools.LinearSolver;

namespace Patrol.Scheduling;

/// <summary>
/// Stage 1 of the model, final version: lexicographic minimax. The basic minimax only fixes the pairs that
/// reach the maximum loss d*; for the remaining clients any split is optimal and the solver returns a vertex, which
/// is close to a fixed schedule for them. Here a sequence of linear programs is solved: minimise the largest loss
/// of the pairs not yet fixed, fix the pairs that cannot go below it in any optimal solution, and repeat until every
/// pair is fixed. The first level is the same d* as the basic minimax.
/// </summary>
public static class LexicographicSolver
{
    // Absolute tolerance on losses, above the numerical precision of GLOP.
    private const double Tolerance = 1e-6;

    // A pair whose slack exceeds this value can still go below the current level.
    private const double FreeThreshold = 1e-5;

    public static CoverageSolution Solve(SchedulingProblem problem)
    {
        var clientCount = problem.Clients.Count;
        var slotCount = problem.Slots.Count;

        // Fixed loss level of each pair; null while the pair is still free. Pairs with weight 0 never bind.
        var level = new double?[clientCount, slotCount];
        for (var i = 0; i < clientCount; i++)
        {
            for (var j = 0; j < slotCount; j++)
            {
                if (problem.Weight(i, j) == 0)
                {
                    level[i, j] = 0;
                }
            }
        }

        if (!FreePairs(level).Any())
        {
            return CoverageSolver.SolveMinimax(problem);
        }

        var firstMaxLoss = double.NaN;
        var coverage = new double[0, 0];
        var rounds = 0;

        while (FreePairs(level).Any())
        {
            rounds++;
            var (status, maxLoss, values) = MinimiseFreeLoss(problem, level);
            if (status != Solver.ResultStatus.OPTIMAL)
            {
                return CoverageSolution.Infeasible(status.ToString());
            }

            if (rounds == 1)
            {
                firstMaxLoss = maxLoss;
            }

            coverage = values;

            var stuck = FindStuckPairs(problem, level, maxLoss);
            if (stuck.Count == 0)
            {
                // Numerical safeguard so that every round fixes at least one pair.
                stuck = FreePairs(level)
                    .Where(p => problem.Weight(p.Client, p.Slot) * (1 - values[p.Client, p.Slot]) >= maxLoss - Tolerance)
                    .ToList();
            }

            if (stuck.Count == 0)
            {
                stuck = FreePairs(level).ToList();
            }

            foreach (var (client, slot) in stuck)
            {
                level[client, slot] = maxLoss;
            }
        }

        return CoverageSolution.Feasible(firstMaxLoss, coverage, rounds);
    }

    /// <summary>Minimises the largest loss of the free pairs, keeping each fixed pair at or below its level.</summary>
    private static (Solver.ResultStatus Status, double MaxLoss, double[,] Coverage) MinimiseFreeLoss(
        SchedulingProblem problem, double?[,] level)
    {
        using var model = CoverageModel.Create(problem);
        var solver = model.Solver;
        var maxLoss = solver.MakeNumVar(0.0, double.PositiveInfinity, "d");

        for (var i = 0; i < problem.Clients.Count; i++)
        {
            for (var j = 0; j < problem.Slots.Count; j++)
            {
                var weight = problem.Weight(i, j);
                if (weight == 0)
                {
                    continue;
                }

                if (level[i, j] is double fixedLevel)
                {
                    // r_i · v_ij · (1 - c_ij) <= level
                    var constraint = solver.MakeConstraint(weight - fixedLevel - Tolerance, double.PositiveInfinity, $"fixed_{i}_{j}");
                    constraint.SetCoefficient(model.Coverage[i, j], weight);
                }
                else
                {
                    // (1) d >= r_i · v_ij · (1 - c_ij)
                    var constraint = solver.MakeConstraint(weight, double.PositiveInfinity, $"loss_{i}_{j}");
                    constraint.SetCoefficient(maxLoss, 1.0);
                    constraint.SetCoefficient(model.Coverage[i, j], weight);
                }
            }
        }

        var objective = solver.Objective();
        objective.SetCoefficient(maxLoss, 1.0);
        objective.SetMinimization();

        var status = solver.Solve();
        return status == Solver.ResultStatus.OPTIMAL
            ? (status, maxLoss.SolutionValue(), model.Values())
            : (status, double.NaN, new double[0, 0]);
    }

    /// <summary>
    /// Free pairs whose loss cannot go below the current level in any optimal solution. Each candidate gets a slack
    /// variable that measures how far below the level it can go; the sum of slacks is maximised. Candidates with
    /// positive slack are free and leave the list; when no candidate can move, the rest are stuck.
    /// </summary>
    private static List<(int Client, int Slot)> FindStuckPairs(SchedulingProblem problem, double?[,] level, double maxLoss)
    {
        var candidates = FreePairs(level).ToList();

        while (candidates.Count > 0)
        {
            using var model = CoverageModel.Create(problem);
            var solver = model.Solver;

            var slack = new Dictionary<(int Client, int Slot), Variable>();
            foreach (var pair in candidates)
            {
                slack[pair] = solver.MakeNumVar(0.0, 1.0, $"t_{pair.Client}_{pair.Slot}");
            }

            for (var i = 0; i < problem.Clients.Count; i++)
            {
                for (var j = 0; j < problem.Slots.Count; j++)
                {
                    var weight = problem.Weight(i, j);
                    if (weight == 0)
                    {
                        continue;
                    }

                    // r_i · v_ij · (1 - c_ij) + t_ij <= limit
                    var limit = level[i, j] ?? maxLoss;
                    var constraint = solver.MakeConstraint(weight - limit - Tolerance, double.PositiveInfinity, $"limit_{i}_{j}");
                    constraint.SetCoefficient(model.Coverage[i, j], weight);
                    if (slack.TryGetValue((i, j), out var t))
                    {
                        constraint.SetCoefficient(t, -1.0);
                    }
                }
            }

            var objective = solver.Objective();
            foreach (var t in slack.Values)
            {
                objective.SetCoefficient(t, 1.0);
            }

            objective.SetMaximization();

            if (solver.Solve() != Solver.ResultStatus.OPTIMAL)
            {
                return candidates;
            }

            var free = candidates.Where(p => slack[p].SolutionValue() > FreeThreshold).ToList();
            if (free.Count == 0)
            {
                return candidates;
            }

            candidates = candidates.Except(free).ToList();
        }

        return candidates;
    }

    private static IEnumerable<(int Client, int Slot)> FreePairs(double?[,] level)
    {
        for (var i = 0; i < level.GetLength(0); i++)
        {
            for (var j = 0; j < level.GetLength(1); j++)
            {
                if (level[i, j] is null)
                {
                    yield return (i, j);
                }
            }
        }
    }
}
