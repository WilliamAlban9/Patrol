using Google.OrTools.LinearSolver;

namespace Patrol.Scheduling;

/// <summary>
/// Stage 1 of the model, basic version: the linear program that computes the coverage probability of each
/// (client, slot) pair. Zero-sum Stackelberg game solved as minimax with the GLOP solver of Google OR-Tools.
/// It only spreads the coverage of the pairs that reach the maximum loss; <see cref="LexicographicSolver"/>
/// extends it to every client, so that lower-risk clients are not left with a nearly fixed schedule.
/// </summary>
public static class CoverageSolver
{
    public static CoverageSolution SolveMinimax(SchedulingProblem problem)
    {
        using var model = CoverageModel.Create(problem);
        var solver = model.Solver;

        var maxLoss = solver.MakeNumVar(0.0, double.PositiveInfinity, "d");

        // (1) d >= r_i · v_ij · (1 - c_ij), written as d + r_i · v_ij · c_ij >= r_i · v_ij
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
            ? CoverageSolution.Feasible(maxLoss.SolutionValue(), model.Values(), rounds: 1)
            : CoverageSolution.Infeasible(status.ToString());
    }
}
