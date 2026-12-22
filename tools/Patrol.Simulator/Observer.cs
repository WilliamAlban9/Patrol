using Patrol.Scheduling;

/// <summary>
/// Observer that learns the schedule (C5). Before each week it estimates, for every pair (client, day of the week
/// and hour) of that week, the probability of a visit as the frequency observed in the previous weeks in which the
/// pair existed, and attacks the pair with the largest expected loss: risk × vulnerability × (1 − estimated
/// frequency). The loss of the week is risk × vulnerability of that pair if it is not visited, and 0 if it is.
/// The first week of each kind of week (service shifts starting on Monday or on Tuesday) is only observed: there is
/// nothing to estimate from yet. The observer always uses the real risk and vulnerability, whatever the strategy.
/// </summary>
internal sealed class Observer
{
    private readonly Scenario scenario;
    private readonly HashSet<string> knownKinds = [];
    private readonly int[] seen;
    private readonly int[] visits;

    public Observer(Scenario scenario)
    {
        this.scenario = scenario;
        seen = new int[scenario.Clients.Count * 7 * 24];
        visits = new int[seen.Length];
    }

    /// <summary>Attacks the week (if there is history), adds the loss to the tally and learns the schedule.</summary>
    public void Week(string kind, IReadOnlyList<WeekSlot> slots, WeeklySchedule schedule, StrategyTally tally)
    {
        if (knownKinds.Contains(kind))
        {
            var best = (Client: -1, Slot: -1, Value: double.MinValue);
            for (var i = 0; i < scenario.Clients.Count; i++)
            {
                for (var j = 0; j < slots.Count; j++)
                {
                    var key = Key(i, slots[j]);
                    var frequency = seen[key] == 0 ? 0.0 : (double)visits[key] / seen[key];
                    var value = Weight(i, slots[j]) * (1 - frequency);
                    if (value > best.Value)
                    {
                        best = (i, j, value);
                    }
                }
            }

            tally.AttackedWeeks++;
            tally.LossSum += schedule.IsScheduled(best.Client, best.Slot) ? 0.0 : Weight(best.Client, slots[best.Slot]);
        }

        knownKinds.Add(kind);
        for (var i = 0; i < scenario.Clients.Count; i++)
        {
            for (var j = 0; j < slots.Count; j++)
            {
                seen[Key(i, slots[j])]++;
            }
        }

        foreach (var round in schedule.Rounds)
        {
            visits[Key(round.ClientIndex, slots[round.SlotIndex])]++;
        }
    }

    private double Weight(int client, WeekSlot slot) => scenario.Clients[client].Risk * scenario.Vulnerability(client, slot);

    // A pair is identified by the client, the day of the week and the hour at which the slot starts.
    private static int Key(int client, WeekSlot slot) =>
        (client * 7 + slot.IsoDayOfWeek - 1) * 24 + slot.StartsAt.Hour;
}

/// <summary>Descriptive statistics and paired comparison of C5 over the repetitions.</summary>
internal static class Statistics
{
    public sealed record Summary(int N, double Mean, double StandardDeviation, double Lower, double Upper);

    /// <summary>Mean, standard deviation and 95 % confidence interval with Student's t.</summary>
    public static Summary Describe(IReadOnlyList<double> values)
    {
        var n = values.Count;
        var mean = values.Average();
        var sd = n > 1 ? Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (n - 1)) : 0.0;
        var half = n > 1 ? StudentT975(n - 1) * sd / Math.Sqrt(n) : 0.0;
        return new Summary(n, mean, sd, mean - half, mean + half);
    }

    /// <summary>Effect size of a paired difference: mean of the differences divided by their standard deviation.</summary>
    public static double CohenDz(Summary differences) =>
        differences.StandardDeviation == 0 ? 0.0 : differences.Mean / differences.StandardDeviation;

    /// <summary>
    /// 97.5 % quantile of Student's t with the given degrees of freedom, by the Cornish–Fisher expansion
    /// (Abramowitz and Stegun, 26.7.5); for 29 degrees of freedom it gives 2.0452.
    /// </summary>
    public static double StudentT975(int degrees)
    {
        const double z = 1.959963984540054;
        double v = degrees;
        var z3 = z * z * z;
        var z5 = z3 * z * z;
        var z7 = z5 * z * z;
        var z9 = z7 * z * z;
        return z
            + (z3 + z) / (4 * v)
            + (5 * z5 + 16 * z3 + 3 * z) / (96 * v * v)
            + (3 * z7 + 19 * z5 + 17 * z3 - 15 * z) / (384 * v * v * v)
            + (79 * z9 + 776 * z7 + 1482 * z5 - 1920 * z3 - 945 * z) / (92160 * v * v * v * v);
    }
}
