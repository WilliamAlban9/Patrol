namespace Patrol.Scheduling;

/// <summary>
/// Stage 2 of the model: draws a concrete weekly schedule from the coverage probabilities.
/// The constraints form a bihierarchy (Budish et al., 2013), so they can be written as a flow network:
/// source → client (n_i − s_i) → (client, shift) with bound 1 → slot (p_it) → sink with bound c_t, plus a return arc
/// from the sink to the source. The probabilities are a fractional circulation in that network, and dependent
/// rounding (Gandhi et al., 2006) turns it into an integral one: while some arc is fractional, take a cycle of
/// fractional arcs and shift it by α in its direction with probability β / (α + β), or by β in the opposite
/// direction otherwise. Every step keeps the expected value of every arc and makes at least one arc integral, so
/// each pair is drawn with probability p_it and every schedule meets the rounds, the capacity and the limit of one
/// round per client and shift.
/// </summary>
public static class ScheduleSampler
{
    // Flows closer than this to an integer are treated as integral (rounding noise of the linear program).
    private const double Epsilon = 1e-6;

    public static WeeklySchedule Sample(SchedulingProblem problem, CoverageSolution solution, int seed)
    {
        if (!solution.IsFeasible)
        {
            throw new ArgumentException("The solution has no coverage probabilities.", nameof(solution));
        }

        var network = FlowNetwork.Build(problem, solution.Coverage);
        network.RoundDependently(new Random(seed));

        var rounds = network.ClientSlotArcs
            .Where(arc => network.Flow(arc.Arc) > 0.5)
            .Select(arc => new ScheduledRound(arc.Client, arc.Slot, problem.Clients[arc.Client].Id, problem.Slots[arc.Slot].Id))
            .ToList();

        return new WeeklySchedule(seed, rounds);
    }

    private sealed class FlowNetwork
    {
        private readonly List<int> from = [];
        private readonly List<int> to = [];
        private readonly List<double> flow = [];
        private readonly List<int>[] adjacency;

        private FlowNetwork(int nodeCount)
        {
            adjacency = Enumerable.Range(0, nodeCount).Select(_ => new List<int>()).ToArray();
        }

        public List<(int Arc, int Client, int Slot)> ClientSlotArcs { get; } = [];

        public double Flow(int arc) => flow[arc];

        public static FlowNetwork Build(SchedulingProblem problem, double[,] coverage)
        {
            var clientCount = problem.Clients.Count;
            var slotCount = problem.Slots.Count;
            var shifts = problem.Slots.Select(s => s.ShiftIndex).Distinct().ToList();
            var shiftOf = problem.Slots.Select(s => shifts.IndexOf(s.ShiftIndex)).ToArray();

            // Probabilities within the tolerance of 0 or 1 are rounding noise of the linear program.
            var p = new double[clientCount, slotCount];
            for (var i = 0; i < clientCount; i++)
            {
                for (var j = 0; j < slotCount; j++)
                {
                    var value = coverage[i, j];
                    p[i, j] = value < Epsilon ? 0.0 : value > 1 - Epsilon ? 1.0 : value;
                }
            }

            // Nodes: 0 source, 1 sink, then clients, (client, shift) pairs and slots.
            const int source = 0;
            const int sink = 1;
            int Client(int i) => 2 + i;
            int ClientShift(int i, int d) => 2 + clientCount + i * shifts.Count + d;
            int Slot(int j) => 2 + clientCount + clientCount * shifts.Count + j;

            var network = new FlowNetwork(2 + clientCount + clientCount * shifts.Count + slotCount);
            var total = 0.0;

            for (var i = 0; i < clientCount; i++)
            {
                var clientFlow = 0.0;
                for (var d = 0; d < shifts.Count; d++)
                {
                    var shiftFlow = 0.0;
                    for (var j = 0; j < slotCount; j++)
                    {
                        if (shiftOf[j] == d && p[i, j] > 0)
                        {
                            var arc = network.AddArc(ClientShift(i, d), Slot(j), p[i, j]);
                            network.ClientSlotArcs.Add((arc, i, j));
                            shiftFlow += p[i, j];
                        }
                    }

                    if (shiftFlow > 0)
                    {
                        network.AddArc(Client(i), ClientShift(i, d), shiftFlow);
                        clientFlow += shiftFlow;
                    }
                }

                if (clientFlow > 0)
                {
                    network.AddArc(source, Client(i), clientFlow);
                    total += clientFlow;
                }
            }

            for (var j = 0; j < slotCount; j++)
            {
                var slotFlow = Enumerable.Range(0, clientCount).Sum(i => p[i, j]);
                if (slotFlow > 0)
                {
                    network.AddArc(Slot(j), sink, slotFlow);
                }
            }

            network.AddArc(sink, source, total);
            return network;
        }

        public void RoundDependently(Random random)
        {
            var maxSteps = 4 * flow.Count + 100;
            for (var step = 0; step < maxSteps; step++)
            {
                var start = FirstFractionalArc();
                if (start < 0)
                {
                    return;
                }

                ShiftOneCycle(from[start], random);
            }

            throw new InvalidOperationException("Dependent rounding did not finish; the probabilities are not a valid circulation.");
        }

        private int AddArc(int tail, int head, double value)
        {
            var arc = flow.Count;
            from.Add(tail);
            to.Add(head);
            flow.Add(IsNearInteger(value) ? Math.Round(value) : value);
            if (IsFractional(arc))
            {
                adjacency[tail].Add(arc);
                adjacency[head].Add(arc);
            }

            return arc;
        }

        private int FirstFractionalArc()
        {
            for (var arc = 0; arc < flow.Count; arc++)
            {
                if (IsFractional(arc))
                {
                    return arc;
                }
            }

            return -1;
        }

        /// <summary>
        /// Walks along fractional arcs from <paramref name="start"/> until a node repeats, then shifts that cycle.
        /// In a circulation every node with a fractional arc has at least two, so the walk always closes a cycle.
        /// </summary>
        private void ShiftOneCycle(int start, Random random)
        {
            var position = new Dictionary<int, int> { [start] = 0 };
            var path = new List<(int Arc, bool Forward)>();
            var current = start;
            var previous = -1;

            while (true)
            {
                var chosen = adjacency[current].FirstOrDefault(arc => arc != previous && IsFractional(arc), -1);
                if (chosen < 0)
                {
                    // Dead end: only possible through rounding noise on the arc we came by. Round it and stop.
                    if (previous >= 0)
                    {
                        flow[previous] = Math.Round(flow[previous]);
                    }

                    return;
                }

                var forward = from[chosen] == current;
                var next = forward ? to[chosen] : from[chosen];
                path.Add((chosen, forward));

                if (position.TryGetValue(next, out var at))
                {
                    Shift(path.GetRange(at, path.Count - at), random);
                    return;
                }

                position[next] = path.Count;
                previous = chosen;
                current = next;
            }
        }

        private void Shift(List<(int Arc, bool Forward)> cycle, Random random)
        {
            // α: largest shift in the direction of the cycle; β: largest shift in the opposite direction.
            var alpha = cycle.Min(c => c.Forward ? Math.Ceiling(flow[c.Arc]) - flow[c.Arc] : flow[c.Arc] - Math.Floor(flow[c.Arc]));
            var beta = cycle.Min(c => c.Forward ? flow[c.Arc] - Math.Floor(flow[c.Arc]) : Math.Ceiling(flow[c.Arc]) - flow[c.Arc]);

            // With probability β / (α + β) shift by +α, otherwise by −β: the expected change of every arc is zero.
            var delta = random.NextDouble() < beta / (alpha + beta) ? alpha : -beta;

            foreach (var (arc, forward) in cycle)
            {
                flow[arc] += forward ? delta : -delta;
                if (IsNearInteger(flow[arc]))
                {
                    flow[arc] = Math.Round(flow[arc]);
                }
            }
        }

        private bool IsFractional(int arc) => !IsNearInteger(flow[arc]);

        private static bool IsNearInteger(double value) => Math.Abs(value - Math.Round(value)) <= Epsilon;
    }
}
