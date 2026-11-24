using Google.OrTools.LinearSolver;

namespace Patrol.Scheduling;

/// <summary>
/// Stage 1 of the model: the linear program that computes the coverage probability of each (client, slot) pair.
/// Zero-sum Stackelberg game solved as minimax with the GLOP solver of Google OR-Tools (D43).
/// </summary>
public static class CoverageSolver
{
    public static CoverageSolution SolveMinimax(SchedulingProblem problem)
    {
        var clients = problem.Clients;
        var slots = problem.Slots;

        using var solver = Solver.CreateSolver("GLOP")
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

        var maxLoss = solver.MakeNumVar(0.0, double.PositiveInfinity, "d");

        // (1) d >= r_i · v_ij · (1 - c_ij), written as d + r_i · v_ij · c_ij >= r_i · v_ij
        for (var i = 0; i < clients.Count; i++)
        {
            for (var j = 0; j < slots.Count; j++)
            {
                var weight = problem.Weight(i, j);
                var constraint = solver.MakeConstraint(weight, double.PositiveInfinity, $"loss_{i}_{j}");
                constraint.SetCoefficient(maxLoss, 1.0);
                constraint.SetCoefficient(coverage[i, j], weight);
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

        // (4) at most one round per client and shift (D56, D60)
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

        var objective = solver.Objective();
        objective.SetCoefficient(maxLoss, 1.0);
        objective.SetMinimization();

        var status = solver.Solve();
        if (status != Solver.ResultStatus.OPTIMAL)
        {
            return CoverageSolution.Infeasible(status.ToString());
        }

        var values = new double[clients.Count, slots.Count];
        for (var i = 0; i < clients.Count; i++)
        {
            for (var j = 0; j < slots.Count; j++)
            {
                values[i, j] = coverage[i, j].SolutionValue();
            }
        }

        return CoverageSolution.Feasible(maxLoss.SolutionValue(), values);
    }
}
