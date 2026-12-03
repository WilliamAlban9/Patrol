using Google.OrTools.LinearSolver;

namespace Patrol.Scheduling;

/// <summary>
/// Stage 1 of the model: computes the coverage probabilities of one supervisor and one week in two priority levels.
/// First the minimum total deficit S* is found, so contracted rounds are never given up to improve protection.
/// Then, with the total deficit kept at S*, the vector of losses is minimised lexicographically: the largest loss
/// first, then the next one, and so on. A single minimax program would leave the lower-risk clients with any
/// optimal split, usually a vertex close to a fixed schedule; the lexicographic solution is unique.
/// </summary>
public static class LexicographicSolver
{
    /// <summary>
    /// Absolute tolerance on losses, deficits and dual values. It is well above the numerical precision of GLOP,
    /// so rounding in the solver cannot fix a pair by mistake.
    /// </summary>
    public const double Tolerance = 1e-6;

    public static CoverageSolution Solve(SchedulingProblem problem)
    {
        // Identical clients receive the same probabilities, so the program is solved once per group of identical
        // clients and the result is copied to every member. The draw is still made with every real client.
        var grouped = problem.GroupIdenticalClients(out var groupOf);
        var solution = SolveGrouped(grouped);
        if (!solution.IsFeasible)
        {
            return solution;
        }

        var coverage = new double[problem.Clients.Count, problem.Slots.Count];
        var deficit = new double[problem.Clients.Count];
        for (var i = 0; i < problem.Clients.Count; i++)
        {
            deficit[i] = solution.Deficit[groupOf[i]];
            for (var j = 0; j < problem.Slots.Count; j++)
            {
                coverage[i, j] = solution.Coverage[groupOf[i], j];
            }
        }

        return CoverageSolution.Feasible(problem, solution.MaxLoss, coverage, deficit, solution.Stages, Tolerance);
    }

    private static CoverageSolution SolveGrouped(SchedulingProblem problem)
    {
        var clientCount = problem.Clients.Count;
        var slotCount = problem.Slots.Count;

        // Deficit stage: S* = min Σ s_i. Zero means a strict schedule exists.
        var (deficitStatus, minimumDeficit) = MinimiseTotalDeficit(problem);
        if (deficitStatus != Solver.ResultStatus.OPTIMAL)
        {
            return CoverageSolution.Infeasible(deficitStatus.ToString());
        }

        // Fixed loss level of each pair; null while the pair is free. Pairs with weight 0 have no loss and
        // never enter the loss constraints.
        var level = new double?[clientCount, slotCount];
        var hasLoss = new bool[clientCount, slotCount];
        for (var i = 0; i < clientCount; i++)
        {
            for (var j = 0; j < slotCount; j++)
            {
                hasLoss[i, j] = problem.Weight(i, j) > 0;
            }
        }

        var firstMaxLoss = double.NaN;
        StageResult last;
        var stages = 0;

        while (true)
        {
            stages++;
            last = SolveStage(problem, level, hasLoss, minimumDeficit);
            if (last.Status != Solver.ResultStatus.OPTIMAL)
            {
                return CoverageSolution.Infeasible(last.Status.ToString());
            }

            if (stages == 1)
            {
                firstMaxLoss = last.MaxLoss;
            }

            var free = FreePairs(level, hasLoss).ToList();
            if (free.Count == 0 || last.MaxLoss <= Tolerance)
            {
                break;
            }

            // A positive dual value means the constraint is tight in every optimal solution (complementary
            // slackness): the pair cannot go below z_k, so it is fixed at that level. The dual values of these
            // constraints add up to one, so at least one pair is fixed in every stage.
            var stuck = free.Where(p => Math.Abs(last.Duals[p.Client, p.Slot]) > Tolerance).ToList();
            if (stuck.Count == 0)
            {
                // Numerical safeguard: fix the pairs that reach the level in the solution found.
                stuck = free
                    .Where(p => problem.Weight(p.Client, p.Slot) * (1 - last.Coverage[p.Client, p.Slot]) >= last.MaxLoss - Tolerance)
                    .ToList();
            }

            if (stuck.Count == 0)
            {
                break;
            }

            foreach (var (client, slot) in stuck)
            {
                level[client, slot] = last.MaxLoss;
            }
        }

        return CoverageSolution.Feasible(problem, firstMaxLoss, last.Coverage, last.Deficit, stages, Tolerance);
    }

    private static (Solver.ResultStatus Status, double MinimumDeficit) MinimiseTotalDeficit(SchedulingProblem problem)
    {
        using var model = CoverageModel.Create(problem);
        var objective = model.Solver.Objective();
        for (var i = 0; i < model.Deficit.Length; i++)
        {
            objective.SetCoefficient(model.Deficit[i], problem.Multiplicity(i));
        }

        objective.SetMinimization();
        var status = model.Solver.Solve();
        return status == Solver.ResultStatus.OPTIMAL
            ? (status, objective.Value())
            : (status, double.NaN);
    }

    /// <summary>
    /// Stage k: min z subject to L_it(p) &lt;= z for every free pair, L_it(p) &lt;= ẑ_it for every fixed pair,
    /// the common constraints, and Σ_i s_i &lt;= S*.
    /// </summary>
    private static StageResult SolveStage(SchedulingProblem problem, double?[,] level, bool[,] hasLoss, double minimumDeficit)
    {
        var clientCount = problem.Clients.Count;
        var slotCount = problem.Slots.Count;

        using var model = CoverageModel.Create(problem);
        var solver = model.Solver;
        model.LimitTotalDeficit(minimumDeficit + Tolerance);

        var maxLoss = solver.MakeNumVar(0.0, double.PositiveInfinity, "z");
        var lossConstraints = new Constraint?[clientCount, slotCount];

        for (var i = 0; i < clientCount; i++)
        {
            for (var j = 0; j < slotCount; j++)
            {
                if (!hasLoss[i, j])
                {
                    continue;
                }

                var weight = problem.Weight(i, j);
                if (level[i, j] is double fixedLevel)
                {
                    // r_i · v_it · (1 - p_it) <= ẑ_it
                    var constraint = solver.MakeConstraint(weight - fixedLevel - Tolerance, double.PositiveInfinity, $"fixed_{i}_{j}");
                    constraint.SetCoefficient(model.Coverage[i, j], weight);
                }
                else
                {
                    // (1) z >= r_i · v_it · (1 - p_it), written as z + r_i · v_it · p_it >= r_i · v_it
                    var constraint = solver.MakeConstraint(weight, double.PositiveInfinity, $"loss_{i}_{j}");
                    constraint.SetCoefficient(maxLoss, 1.0);
                    constraint.SetCoefficient(model.Coverage[i, j], weight);
                    lossConstraints[i, j] = constraint;
                }
            }
        }

        var objective = solver.Objective();
        objective.SetCoefficient(maxLoss, 1.0);
        objective.SetMinimization();

        var status = solver.Solve();
        if (status != Solver.ResultStatus.OPTIMAL)
        {
            return new StageResult(status, double.NaN, new double[0, 0], [], new double[0, 0]);
        }

        var duals = new double[clientCount, slotCount];
        for (var i = 0; i < clientCount; i++)
        {
            for (var j = 0; j < slotCount; j++)
            {
                duals[i, j] = lossConstraints[i, j]?.DualValue() ?? 0.0;
            }
        }

        return new StageResult(status, maxLoss.SolutionValue(), model.Values(), model.DeficitValues(), duals);
    }

    private static IEnumerable<(int Client, int Slot)> FreePairs(double?[,] level, bool[,] hasLoss)
    {
        for (var i = 0; i < level.GetLength(0); i++)
        {
            for (var j = 0; j < level.GetLength(1); j++)
            {
                if (hasLoss[i, j] && level[i, j] is null)
                {
                    yield return (i, j);
                }
            }
        }
    }

    private sealed record StageResult(
        Solver.ResultStatus Status, double MaxLoss, double[,] Coverage, double[] Deficit, double[,] Duals);
}
