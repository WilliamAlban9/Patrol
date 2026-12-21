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
/// <remarks>
/// The linear program returns probabilities with a small numerical error (up to the solver tolerance), so a client
/// can add up to 2.999999 rounds or a slot to 5.000001. Rounding such a network in floating point can lose a whole
/// round. To make the guarantee exact, the flows are handled as whole numbers of units (one round = 10⁹ units) and,
/// before rounding, a repair step builds an exact circulation that meets every bound and differs from the
/// probabilities by at most about 10⁻⁵: the probabilities are scaled down slightly so that no bound is exceeded,
/// and the missing units of each client are added back along augmenting paths (maximum flow).
/// </remarks>
public static class ScheduleSampler
{
    /// <summary>Units in one round: flows are exact whole numbers of units.</summary>
    private const long Unit = 1_000_000_000;

    // Probabilities closer than this to 0 or 1 are treated as 0 or 1 (noise of the linear program).
    private const double Epsilon = 1e-6;

    // Relative reduction applied before the repair, larger than the solver tolerance, so that no bound is exceeded.
    private const double Shrink = 1e-5;

    public static WeeklySchedule Sample(SchedulingProblem problem, CoverageSolution solution, int seed)
    {
        if (!solution.IsFeasible)
        {
            throw new ArgumentException("The solution has no coverage probabilities.", nameof(solution));
        }

        var network = FlowNetwork.Build(problem, solution);
        network.RoundDependently(new Random(seed));

        var rounds = network.ClientSlotArcs
            .Where(arc => network.Flow(arc.Arc) == Unit)
            .Select(arc => new ScheduledRound(arc.Client, arc.Slot, problem.Clients[arc.Client].Id, problem.Slots[arc.Slot].Id))
            .ToList();

        return new WeeklySchedule(seed, rounds);
    }

    private sealed class FlowNetwork
    {
        private readonly List<int> from = [];
        private readonly List<int> to = [];
        private readonly List<long> capacity = [];
        private readonly List<long> flow = [];
        private readonly List<int>[] arcsOf;

        private FlowNetwork(int nodeCount)
        {
            arcsOf = Enumerable.Range(0, nodeCount).Select(_ => new List<int>()).ToArray();
        }

        public List<(int Arc, int Client, int Slot)> ClientSlotArcs { get; } = [];

        public long Flow(int arc) => flow[arc];

        public static FlowNetwork Build(SchedulingProblem problem, CoverageSolution solution)
        {
            var clientCount = problem.Clients.Count;
            var slotCount = problem.Slots.Count;
            var shifts = problem.Slots.Select(s => s.ShiftIndex).Distinct().ToList();
            var shiftOf = problem.Slots.Select(s => shifts.IndexOf(s.ShiftIndex)).ToArray();

            // Nodes: 0 source, 1 sink, then clients, (client, shift) pairs and slots.
            const int source = 0;
            const int sink = 1;
            int Client(int i) => 2 + i;
            int ClientShift(int i, int d) => 2 + clientCount + i * shifts.Count + d;
            int Slot(int j) => 2 + clientCount + clientCount * shifts.Count + j;

            var network = new FlowNetwork(2 + clientCount + clientCount * shifts.Count + slotCount);

            // Starting flow: the probabilities, slightly reduced and in whole units, so that every bound holds.
            // Pairs with probability 0 get an arc too (starting at 0), so the repair can use them if it must;
            // they are added after the others, so the repair prefers the pairs the model already uses.
            var clientArcs = new int[clientCount];
            var shiftArcs = new int[clientCount, shifts.Count];
            var slotArcs = new int[slotCount];
            var targets = new long[clientCount];
            var shiftFlow = new long[clientCount, shifts.Count];
            var slotFlow = new long[slotCount];

            for (var i = 0; i < clientCount; i++)
            {
                var target = problem.Clients[i].ContractedRounds - solution.Deficit[i];
                if (Math.Abs(target - Math.Round(target)) <= CoverageSolution.DeficitNoise)
                {
                    target = Math.Round(target);
                }

                targets[i] = (long)Math.Round(target * Unit);
            }

            var pairs = new List<(int Client, int Slot, long Start, bool InSupport)>();
            for (var i = 0; i < clientCount; i++)
            {
                var clean = new double[slotCount];
                for (var j = 0; j < slotCount; j++)
                {
                    var p = solution.Coverage[i, j];
                    clean[j] = p < Epsilon ? 0.0 : p > 1 - Epsilon ? 1.0 : p;
                }

                // A client never starts above its target, even when its target is a small fraction (elastic case).
                var sum = clean.Sum() * Unit;
                var factor = (1 - Shrink) * (sum > targets[i] ? targets[i] / sum : 1.0);

                for (var j = 0; j < slotCount; j++)
                {
                    var p = clean[j];
                    var start = (long)Math.Floor(p * factor * Unit);
                    pairs.Add((i, j, start, p > 0));
                    shiftFlow[i, shiftOf[j]] += start;
                    slotFlow[j] += start;
                }
            }

            var clientFlow = new long[clientCount];
            for (var i = 0; i < clientCount; i++)
            {
                for (var d = 0; d < shifts.Count; d++)
                {
                    clientFlow[i] += shiftFlow[i, d];
                }

                clientArcs[i] = network.AddArc(source, Client(i), targets[i], clientFlow[i]);
                for (var d = 0; d < shifts.Count; d++)
                {
                    shiftArcs[i, d] = network.AddArc(Client(i), ClientShift(i, d), Unit, shiftFlow[i, d]);
                }
            }

            foreach (var (i, j, start, _) in pairs.OrderBy(pair => pair.InSupport ? 0 : 1))
            {
                var arc = network.AddArc(ClientShift(i, shiftOf[j]), Slot(j), Unit, start);
                network.ClientSlotArcs.Add((arc, i, j));
            }

            for (var j = 0; j < slotCount; j++)
            {
                slotArcs[j] = network.AddArc(Slot(j), sink, problem.Slots[j].Capacity * Unit, slotFlow[j]);
            }

            network.Repair(source, sink, targets, clientArcs);

            // Return arc: closes the circulation with the total number of rounds.
            var total = clientArcs.Sum(arc => network.flow[arc]);
            network.AddArc(sink, source, total, total);
            return network;
        }

        /// <summary>
        /// Adds the missing units of every client along shortest augmenting paths (Edmonds–Karp). First the clients
        /// with a whole number of rounds are completed exactly, without letting the others grow; then the clients with
        /// a fractional target (elastic schedule) take what is left. A solution of the model guarantees that the
        /// first phase succeeds; in the second, a fractional target may stay short only by numerical noise.
        /// </summary>
        private void Repair(int source, int sink, long[] targets, int[] clientArcs)
        {
            var whole = targets.Select(t => t % Unit == 0).ToArray();
            var saved = clientArcs.Select(arc => capacity[arc]).ToArray();

            for (var i = 0; i < clientArcs.Length; i++)
            {
                if (!whole[i])
                {
                    capacity[clientArcs[i]] = flow[clientArcs[i]];
                }
            }

            while (Enumerable.Range(0, clientArcs.Length).Any(i => whole[i] && flow[clientArcs[i]] < targets[i]))
            {
                if (!Augment(source, sink))
                {
                    throw new InvalidOperationException(
                        "The coverage probabilities cannot be repaired into a valid schedule; the model solution is not feasible.");
                }
            }

            for (var i = 0; i < clientArcs.Length; i++)
            {
                capacity[clientArcs[i]] = saved[i];
            }

            while (Enumerable.Range(0, clientArcs.Length).Any(i => flow[clientArcs[i]] < targets[i]) && Augment(source, sink))
            {
            }

            for (var i = 0; i < clientArcs.Length; i++)
            {
                if (targets[i] - flow[clientArcs[i]] > CoverageSolution.DeficitNoise * Unit)
                {
                    throw new InvalidOperationException(
                        "The coverage probabilities cannot be repaired into a valid schedule; the model solution is not feasible.");
                }

                // The arc keeps the flow it really carries, so the circulation stays exact.
                capacity[clientArcs[i]] = flow[clientArcs[i]];
            }
        }

        /// <summary>Pushes flow along one shortest path from the source to the sink; false when there is none.</summary>
        private bool Augment(int source, int sink)
        {
            var previousArc = new int[arcsOf.Length];
            Array.Fill(previousArc, -1);
            var reached = new bool[arcsOf.Length];
            reached[source] = true;
            var queue = new Queue<int>();
            queue.Enqueue(source);

            while (queue.Count > 0 && !reached[sink])
            {
                var node = queue.Dequeue();
                foreach (var arc in arcsOf[node])
                {
                    var forward = from[arc] == node;
                    var next = forward ? to[arc] : from[arc];
                    var residual = forward ? capacity[arc] - flow[arc] : flow[arc];
                    if (!reached[next] && residual > 0)
                    {
                        reached[next] = true;
                        previousArc[next] = arc;
                        queue.Enqueue(next);
                    }
                }
            }

            if (!reached[sink])
            {
                return false;
            }

            var bottleneck = long.MaxValue;
            for (var node = sink; node != source;)
            {
                var arc = previousArc[node];
                var forward = to[arc] == node;
                bottleneck = Math.Min(bottleneck, forward ? capacity[arc] - flow[arc] : flow[arc]);
                node = forward ? from[arc] : to[arc];
            }

            for (var node = sink; node != source;)
            {
                var arc = previousArc[node];
                var forward = to[arc] == node;
                flow[arc] += forward ? bottleneck : -bottleneck;
                node = forward ? from[arc] : to[arc];
            }

            return true;
        }

        public void RoundDependently(Random random)
        {
            // The fractional arcs of each node are kept in a list that is rebuilt as arcs become integral.
            var fractional = arcsOf.Select(list => list.Where(IsFractional).ToList()).ToArray();
            var maxSteps = 4 * flow.Count + 100;
            for (var step = 0; step < maxSteps; step++)
            {
                var start = FirstFractionalNode(fractional);
                if (start < 0)
                {
                    return;
                }

                ShiftOneCycle(start, fractional, random);
            }

            throw new InvalidOperationException("Dependent rounding did not finish; the probabilities are not a valid circulation.");
        }

        private int AddArc(int tail, int head, long arcCapacity, long value)
        {
            var arc = flow.Count;
            from.Add(tail);
            to.Add(head);
            capacity.Add(arcCapacity);
            flow.Add(value);
            arcsOf[tail].Add(arc);
            arcsOf[head].Add(arc);
            return arc;
        }

        private static int FirstFractionalNode(List<int>[] fractional)
        {
            for (var node = 0; node < fractional.Length; node++)
            {
                if (fractional[node].Count > 0)
                {
                    return node;
                }
            }

            return -1;
        }

        /// <summary>
        /// Walks along fractional arcs from <paramref name="start"/> until a node repeats, then shifts that cycle.
        /// The flow is an exact circulation in whole units, so every node with a fractional arc has at least two and
        /// the walk always closes a cycle.
        /// </summary>
        private void ShiftOneCycle(int start, List<int>[] fractional, Random random)
        {
            var position = new Dictionary<int, int> { [start] = 0 };
            var path = new List<(int Arc, bool Forward)>();
            var current = start;
            var previous = -1;

            while (true)
            {
                var chosen = fractional[current].FirstOrDefault(arc => arc != previous, -1);
                if (chosen < 0)
                {
                    throw new InvalidOperationException("Dependent rounding reached a dead end; the flow is not a circulation.");
                }

                var forward = from[chosen] == current;
                var next = forward ? to[chosen] : from[chosen];
                path.Add((chosen, forward));

                if (position.TryGetValue(next, out var at))
                {
                    Shift(path.GetRange(at, path.Count - at), fractional, random);
                    return;
                }

                position[next] = path.Count;
                previous = chosen;
                current = next;
            }
        }

        private void Shift(List<(int Arc, bool Forward)> cycle, List<int>[] fractional, Random random)
        {
            // α: largest shift in the direction of the cycle; β: largest shift in the opposite direction.
            var alpha = cycle.Min(c => c.Forward ? Up(flow[c.Arc]) : Down(flow[c.Arc]));
            var beta = cycle.Min(c => c.Forward ? Down(flow[c.Arc]) : Up(flow[c.Arc]));

            // With probability β / (α + β) shift by +α, otherwise by −β: the expected change of every arc is zero.
            var delta = random.NextDouble() < (double)beta / (alpha + beta) ? alpha : -beta;

            foreach (var (arc, forward) in cycle)
            {
                flow[arc] += forward ? delta : -delta;
                if (!IsFractional(arc))
                {
                    fractional[from[arc]].Remove(arc);
                    fractional[to[arc]].Remove(arc);
                }
            }
        }

        // Distance to the next whole round above and below a fractional flow.
        private static long Up(long value) => Unit - value % Unit;

        private static long Down(long value) => value % Unit;

        private bool IsFractional(int arc) => flow[arc] % Unit != 0;
    }
}
