using Patrol.Scheduling;

/// <summary>Result of checking one weekly schedule against the hard constraints.</summary>
/// <param name="ExactRounds">C1: every client has exactly its contracted rounds.</param>
/// <param name="WithinCapacity">C2: no slot has more rounds than its capacity.</param>
/// <param name="OnePerShift">C2: no client has more than one round in the same shift.</param>
internal sealed record CheckResult(bool ExactRounds, bool WithinCapacity, bool OnePerShift)
{
    public bool IsValid => ExactRounds && WithinCapacity && OnePerShift;
}

/// <summary>Checks of criteria C1 and C2 on a concrete schedule, whatever strategy produced it.</summary>
internal static class ScheduleChecks
{
    public static CheckResult Check(Scenario scenario, IReadOnlyList<WeekSlot> week, WeeklySchedule schedule)
    {
        var perClient = new int[scenario.Clients.Count];
        var perSlot = new int[week.Count];
        var clientShifts = new HashSet<(int Client, int Shift)>();
        var onePerShift = true;

        foreach (var round in schedule.Rounds)
        {
            perClient[round.ClientIndex]++;
            perSlot[round.SlotIndex]++;
            onePerShift &= clientShifts.Add((round.ClientIndex, week[round.SlotIndex].ShiftIndex));
        }

        var exact = Enumerable.Range(0, perClient.Length)
            .All(i => perClient[i] == scenario.Clients[i].ContractedRounds);
        var capacity = Enumerable.Range(0, perSlot.Length).All(j => perSlot[j] <= week[j].Capacity);
        return new CheckResult(exact, capacity, onePerShift);
    }
}
