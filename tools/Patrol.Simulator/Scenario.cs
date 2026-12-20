using Patrol.Scheduling;

/// <summary>Property types of the synthetic scenario, the same four as the sample data of the application.</summary>
internal enum PropertyKind
{
    Housing,
    Shop,
    Warehouse,
    Office,
}

/// <summary>A synthetic client with rounds of one supervisor.</summary>
/// <param name="Id">Identifier, from 1.</param>
/// <param name="Zone">Zone of the supervisor, from 1.</param>
/// <param name="RouteOrder">Position on the supervisor's route (zone by zone), used by the fixed schedule.</param>
/// <param name="Kind">Property type, which gives the vulnerability profile.</param>
/// <param name="Risk">Risk level from 1 to 5.</param>
/// <param name="ContractedRounds">Exact rounds per week.</param>
internal sealed record SimClient(int Id, int Zone, int RouteOrder, PropertyKind Kind, int Risk, int ContractedRounds);

/// <summary>
/// Synthetic scenario of one supervisor: clients with rounds, one-hour slots and the 24 × 24 rotation. The weeks are
/// built with the same <see cref="WeekPlanner"/> as the web application, so the simulator evaluates the same model
/// input that the application solves. Every parameter is a declared design assumption, not company data.
/// </summary>
internal sealed class Scenario
{
    /// <summary>Monday of the first simulated week. The rotation starts with a service shift on that day.</summary>
    public static readonly DateOnly FirstMonday = new(2027, 1, 4);

    /// <summary>
    /// Average stay of 2 min and travel of 10 min between clients: the company gives 8 to 10 min of travel and the
    /// upper end is used, so the results also hold with shorter travel.
    /// </summary>
    public static readonly VisitTimes Times = new(StayMinutes: 2, TravelMinutes: 10);

    public Scenario(int seed, IReadOnlyList<SimClient> clients)
    {
        Seed = seed;
        Clients = clients;
        ModelClients = clients.Select(c => new ClientInput(c.Id, c.Risk, c.ContractedRounds)).ToList();

        // 24 company slots of one hour from 08:00 to 08:00, without reserved minutes.
        Slots = Enumerable.Range(0, 24)
            .Select(h => new SlotDefinition(h + 1, new TimeOnly((8 + h) % 24, 0), new TimeOnly((9 + h) % 24, 0), 0))
            .ToList();
        Pattern = new ShiftPattern(new TimeOnly(8, 0), 24, FirstMonday, ShiftsOn: 1, ShiftsOff: 1);
    }

    public int Seed { get; }

    public IReadOnlyList<SimClient> Clients { get; }

    public IReadOnlyList<ClientInput> ModelClients { get; }

    public IReadOnlyList<SlotDefinition> Slots { get; }

    public ShiftPattern Pattern { get; }

    /// <summary>Slots of the given week (0 = first week) where the supervisor can make rounds.</summary>
    public IReadOnlyList<WeekSlot> BuildWeek(int week) =>
        WeekPlanner.Build(FirstMonday.AddDays(7 * week), Pattern, Slots, Times);

    /// <summary>
    /// Model input for one week. With <paramref name="uniform"/> every risk and vulnerability is 1: the same model and
    /// the same sampling spread the rounds without weighting (the uniform randomisation strategy).
    /// </summary>
    public SchedulingProblem CreateProblem(IReadOnlyList<WeekSlot> week, bool uniform = false)
    {
        if (!uniform)
        {
            return WeekPlanner.CreateProblem(ModelClients, week, (i, slot) => Vulnerability(Clients[i].Kind, slot));
        }

        var flat = ModelClients.Select(c => c with { Risk = 1 }).ToList();
        return WeekPlanner.CreateProblem(flat, week, (_, _) => 1.0);
    }

    /// <summary>Real vulnerability of a pair, used by the observer whatever the strategy.</summary>
    public double Vulnerability(int client, WeekSlot slot) => Vulnerability(Clients[client].Kind, slot);

    /// <summary>
    /// Illustrative profiles by hour, the same as the sample data of the application: housing is exposed while empty
    /// (working hours); shops, warehouses and offices while closed (night), and warehouses and offices also during
    /// the weekend. Every weight is above 0.
    /// </summary>
    public static double Vulnerability(PropertyKind kind, WeekSlot slot)
    {
        var h = slot.StartsAt.Hour;
        var weekend = slot.IsoDayOfWeek >= 6;
        return kind switch
        {
            PropertyKind.Housing => h is >= 8 and <= 17 ? 0.9 : h is >= 18 and <= 21 ? 0.5 : 0.3,
            PropertyKind.Shop => h is >= 22 or < 6 ? 0.9 : h is >= 19 or < 8 ? 0.6 : h < 10 ? 0.4 : 0.2,
            PropertyKind.Warehouse => h is >= 22 or < 6 ? 1.0 : weekend ? 0.8 : h is >= 18 or < 8 ? 0.7 : 0.3,
            _ => h is >= 22 or < 6 ? 0.8 : weekend ? 0.8 : h is >= 18 or < 8 ? 0.6 : 0.2,
        };
    }
}

/// <summary>Builds synthetic scenarios with a seed, so every repetition can be reproduced.</summary>
internal static class ScenarioGenerator
{
    // Heterogeneous risk (levels 1 to 5), property types and zones. Zone shares follow the client counts of one
    // supervisor's sectors (110, 67 and 23 clients of all plans); every client has 3 rounds (Pack 3 and 4).
    private static readonly double[] RiskShares = [0.15, 0.25, 0.30, 0.20, 0.10];
    private static readonly double[] KindShares = [0.45, 0.30, 0.15, 0.10];
    private static readonly double[] ZoneShares = [0.55, 0.34, 0.11];
    private const int RoundsPerClient = 3;

    public static Scenario Create(int clientCount, int seed)
    {
        var random = new Random(seed);
        var drafts = new List<(int Zone, PropertyKind Kind, int Risk, double Position)>();
        for (var i = 0; i < clientCount; i++)
        {
            drafts.Add((
                Draw(random, ZoneShares) + 1,
                (PropertyKind)Draw(random, KindShares),
                Draw(random, RiskShares) + 1,
                random.NextDouble()));
        }

        // Route order: zone by zone and, inside a zone, by a random position along the route.
        var clients = drafts
            .OrderBy(d => d.Zone).ThenBy(d => d.Position)
            .Select((d, index) => new SimClient(index + 1, d.Zone, index + 1, d.Kind, d.Risk, RoundsPerClient))
            .ToList();

        return new Scenario(seed, clients);
    }

    private static int Draw(Random random, double[] shares)
    {
        var u = random.NextDouble();
        for (var k = 0; k < shares.Length - 1; k++)
        {
            u -= shares[k];
            if (u < 0)
            {
                return k;
            }
        }

        return shares.Length - 1;
    }
}
