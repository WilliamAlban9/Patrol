namespace Patrol.Scheduling;

/// <summary>A round of the weekly schedule: a client visited in a concrete slot.</summary>
public sealed record ScheduledRound(int ClientIndex, int SlotIndex, int ClientId, int SlotId);

/// <summary>
/// A concrete weekly schedule drawn from the coverage probabilities. The seed makes the draw reproducible:
/// the same probabilities and the same seed always give the same schedule.
/// </summary>
public sealed class WeeklySchedule
{
    private readonly HashSet<(int Client, int Slot)> pairs;

    public WeeklySchedule(int seed, IReadOnlyList<ScheduledRound> rounds)
    {
        Seed = seed;
        Rounds = rounds;
        pairs = rounds.Select(r => (r.ClientIndex, r.SlotIndex)).ToHashSet();
    }

    public int Seed { get; }

    public IReadOnlyList<ScheduledRound> Rounds { get; }

    public bool IsScheduled(int client, int slot) => pairs.Contains((client, slot));

    public int RoundsOf(int client) => Rounds.Count(r => r.ClientIndex == client);
}
