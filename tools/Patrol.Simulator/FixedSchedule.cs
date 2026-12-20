using Patrol.Scheduling;

/// <summary>
/// Fixed schedule by route, the current practice of the company: every client is visited always at the same hour,
/// on the first service shifts of the week, following the route zone by zone until each slot is full. It has no
/// priorities and no randomness, so it gives the same schedule every week with the same number of shifts.
/// </summary>
internal static class FixedSchedule
{
    /// <summary>
    /// Company slot (hour) of each client: the route is walked in order and each slot of the shift is filled up to
    /// its capacity before moving to the next one, starting at the beginning of the shift (08:00).
    /// </summary>
    public static int[] AssignHours(Scenario scenario)
    {
        // Every service shift has the same slots and capacities; the first one of the first week is used as template.
        var template = scenario.BuildWeek(0);
        var firstShift = template.Where(s => s.ShiftIndex == template[0].ShiftIndex).OrderBy(s => s.StartsAt).ToList();

        var hourOf = new int[scenario.Clients.Count];
        var slot = 0;
        var used = 0;
        foreach (var client in scenario.Clients.OrderBy(c => c.RouteOrder))
        {
            while (slot < firstShift.Count && used >= firstShift[slot].Capacity)
            {
                slot++;
                used = 0;
            }

            if (slot == firstShift.Count)
            {
                throw new InvalidOperationException(
                    "The fixed schedule needs every client in one shift: there are more clients than places per shift.");
            }

            hourOf[client.Id - 1] = firstShift[slot].TimeSlotId;
            used++;
        }

        return hourOf;
    }

    /// <summary>
    /// Schedule of one week: each client at its fixed hour on its first n_i service shifts. If a client has more
    /// rounds than the week has shifts, the missing rounds are left out and the check of contracted rounds fails.
    /// </summary>
    public static WeeklySchedule Build(Scenario scenario, IReadOnlyList<WeekSlot> week, int[] hourOf)
    {
        var shifts = week.Select(s => s.ShiftIndex).Distinct().Order().ToList();
        var rounds = new List<ScheduledRound>();
        for (var i = 0; i < scenario.Clients.Count; i++)
        {
            foreach (var shift in shifts.Take(scenario.Clients[i].ContractedRounds))
            {
                var j = IndexOf(week, shift, hourOf[i]);
                if (j >= 0)
                {
                    rounds.Add(new ScheduledRound(i, j, scenario.Clients[i].Id, j));
                }
            }
        }

        return new WeeklySchedule(seed: 0, rounds);
    }

    private static int IndexOf(IReadOnlyList<WeekSlot> week, int shift, int timeSlotId)
    {
        for (var j = 0; j < week.Count; j++)
        {
            if (week[j].ShiftIndex == shift && week[j].TimeSlotId == timeSlotId)
            {
                return j;
            }
        }

        return -1;
    }
}
