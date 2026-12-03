namespace Patrol.Scheduling;

/// <summary>A client with preventive rounds in one of the supervisor's zones.</summary>
/// <param name="Id">Client identifier, kept only to trace results back.</param>
/// <param name="Risk">Risk level from 1 to 5 (r_i).</param>
/// <param name="ContractedRounds">Exact number of rounds per week (n_i).</param>
public sealed record ClientInput(int Id, int Risk, int ContractedRounds);

/// <summary>A concrete time slot of the week (a block of hours on a given shift).</summary>
/// <param name="Id">Slot identifier, kept only to trace results back.</param>
/// <param name="ShiftIndex">Shift the slot belongs to; at most one round per client and shift.</param>
/// <param name="Capacity">Rounds that fit in the slot (c_t); 0 on rest shifts.</param>
public sealed record SlotInput(int Id, int ShiftIndex, int Capacity);

/// <summary>
/// Input of the scheduling model for one supervisor and one week, with the clients of all the supervisor's zones:
/// the zones share the supervisor's capacity, so they are solved together. It has no dependency on the database or
/// the web application, so the simulator and the application solve exactly the same problem.
/// </summary>
public sealed class SchedulingProblem
{
    private readonly double[,] vulnerability;

    // Clients each entry stands for; 1 except in the grouped problem built by GroupIdenticalClients.
    private int[] multiplicity;

    /// <param name="clients">Clients of the supervisor's zones.</param>
    /// <param name="slots">Slots of the week.</param>
    /// <param name="vulnerability">Weight between 0 and 1 for each (client, slot) pair (v_it), indexed by position.</param>
    public SchedulingProblem(IReadOnlyList<ClientInput> clients, IReadOnlyList<SlotInput> slots, double[,] vulnerability)
    {
        if (vulnerability.GetLength(0) != clients.Count || vulnerability.GetLength(1) != slots.Count)
        {
            throw new ArgumentException("The vulnerability matrix must have one row per client and one column per slot.");
        }

        foreach (var client in clients)
        {
            if (client.Risk is < 1 or > 5)
            {
                throw new ArgumentException($"Client {client.Id}: risk must be between 1 and 5.");
            }

            if (client.ContractedRounds < 0)
            {
                throw new ArgumentException($"Client {client.Id}: contracted rounds cannot be negative.");
            }
        }

        foreach (double weight in vulnerability)
        {
            if (weight is < 0 or > 1)
            {
                throw new ArgumentException("Vulnerability weights must be between 0 and 1.");
            }
        }

        for (var j = 0; j < slots.Count; j++)
        {
            if (slots[j].Capacity < 0)
            {
                throw new ArgumentException($"Slot {slots[j].Id}: capacity cannot be negative.");
            }

            // Assumption of the model: on a service slot every pair has a positive weight. With a zero weight the
            // pair has no loss, its probability is left undetermined and could become a fixed pattern.
            if (slots[j].Capacity == 0)
            {
                continue;
            }

            for (var i = 0; i < clients.Count; i++)
            {
                if (vulnerability[i, j] <= 0)
                {
                    throw new ArgumentException(
                        $"Slot {slots[j].Id}: every service slot needs a vulnerability above 0 (client {clients[i].Id}).");
                }
            }
        }

        Clients = clients;
        Slots = slots;
        this.vulnerability = vulnerability;
        multiplicity = Enumerable.Repeat(1, clients.Count).ToArray();
    }

    public IReadOnlyList<ClientInput> Clients { get; }

    public IReadOnlyList<SlotInput> Slots { get; }

    public double Vulnerability(int client, int slot) => vulnerability[client, slot];

    /// <summary>Loss caused by an attack on the pair if it is not covered: r_i · v_it.</summary>
    public double Weight(int client, int slot) => Clients[client].Risk * vulnerability[client, slot];

    /// <summary>Number of real clients an entry stands for (1 unless the problem is grouped).</summary>
    internal int Multiplicity(int client) => multiplicity[client];

    /// <summary>
    /// Groups the clients that are identical for the model (same risk, contracted rounds and vulnerability in every
    /// slot). The lexicographic solution is unique and swapping two identical clients turns an optimal solution
    /// into another one, so identical clients always receive the same probabilities. Solving one entry per group,
    /// with capacity and deficit counted by the size of the group, gives the same result with a much smaller
    /// program. groupOf maps every client to its group.
    /// </summary>
    internal SchedulingProblem GroupIdenticalClients(out int[] groupOf)
    {
        var groups = new Dictionary<string, int>();
        var representatives = new List<int>();
        var sizes = new List<int>();
        groupOf = new int[Clients.Count];

        for (var i = 0; i < Clients.Count; i++)
        {
            var key = new System.Text.StringBuilder($"{Clients[i].Risk}|{Clients[i].ContractedRounds}");
            for (var j = 0; j < Slots.Count; j++)
            {
                key.Append('|').Append(BitConverter.DoubleToInt64Bits(vulnerability[i, j]));
            }

            if (!groups.TryGetValue(key.ToString(), out var group))
            {
                group = representatives.Count;
                groups.Add(key.ToString(), group);
                representatives.Add(i);
                sizes.Add(0);
            }

            groupOf[i] = group;
            sizes[group] += multiplicity[i];
        }

        var weights = new double[representatives.Count, Slots.Count];
        for (var g = 0; g < representatives.Count; g++)
        {
            for (var j = 0; j < Slots.Count; j++)
            {
                weights[g, j] = vulnerability[representatives[g], j];
            }
        }

        var grouped = new SchedulingProblem(representatives.Select(i => Clients[i]).ToList(), Slots, weights)
        {
            multiplicity = sizes.ToArray(),
        };
        return grouped;
    }
}
