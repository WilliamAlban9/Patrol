using Google.OrTools.LinearSolver;

namespace Patrol.Scheduling;

/// <summary>
/// Stage 1 of the model, basic version: a single minimax linear program over strict schedules, solved with the
/// GLOP solver of Google OR-Tools. It is kept as the "before" reference: it only spreads the coverage of the pairs
/// that reach the maximum loss, and it has no answer when no strict schedule exists.
/// <see cref="LexicographicSolver"/> is the version used by the application and the simulator.
/// </summary>
public static class CoverageSolver
{
    public static CoverageSolution SolveMinimax(SchedulingProblem problem)
    {
        using var model = CoverageModel.Create(problem, allowDeficit: false);
        var solver = model.Solver;

        var maxLoss = solver.MakeNumVar(0.0, double.PositiveInfinity, "z");

        // (1) z >= r_i · v_it · (1 - p_it), written as z + r_i · v_it · p_it >= r_i · v_it
        for (var i = 0; i < problem.Clients.Count; i++)
        {
            for (var j = 0; j < problem.Slots.Count; j++)
            {
                var weight = problem.Weight(i, j);
                var constraint = solver.MakeConstraint(weight, double.PositiveInfinity, $"loss_{i}_{j}");
                constraint.SetCoefficient(maxLoss, 1.0);
                constraint.SetCoefficient(model.Coverage[i, j], weight);
            }
        }

        var objective = solver.Objective();
        objective.SetCoefficient(maxLoss, 1.0);
        objective.SetMinimization();

        var status = solver.Solve();
        return status == Solver.ResultStatus.OPTIMAL
            ? CoverageSolution.Feasible(problem, maxLoss.SolutionValue(), model.Values(), model.DeficitValues(), stages: 1, tolerance: 0)
            : CoverageSolution.Infeasible(status.ToString());
    }
}
