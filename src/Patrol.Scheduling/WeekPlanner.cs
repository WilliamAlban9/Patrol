namespace Patrol.Scheduling;

/// <summary>Work pattern of a supervisor: shifts of fixed length that rotate between service and rest.</summary>
/// <param name="ShiftStartTime">Clock time at which every shift starts (08:00 in the case study).</param>
/// <param name="ShiftHours">Length of a shift, from 1 to 24 hours.</param>
/// <param name="RotationAnchorDate">Date of a known service shift; the rotation is counted from it.</param>
/// <param name="ShiftsOn">Consecutive service shifts in each cycle.</param>
/// <param name="ShiftsOff">Consecutive rest shifts in each cycle.</param>
public sealed record ShiftPattern(TimeOnly ShiftStartTime, int ShiftHours, DateOnly RotationAnchorDate, int ShiftsOn, int ShiftsOff);

/// <summary>A time slot defined for the company (for example 08:00 to 09:00) used by the supervisor.</summary>
/// <param name="TimeSlotId">Identifier of the company slot.</param>
/// <param name="StartTime">Clock time at which the slot starts.</param>
/// <param name="EndTime">Clock time at which the slot ends; earlier than the start when it crosses midnight.</param>
/// <param name="ReservedMinutes">Minutes kept for fixed-hour rounds and alarms, outside the model.</param>
public sealed record SlotDefinition(int TimeSlotId, TimeOnly StartTime, TimeOnly EndTime, int ReservedMinutes);

/// <summary>Average minutes of a visit, used to turn the length of a slot into a number of rounds.</summary>
/// <param name="StayMinutes">Average stay at the property (e).</param>
/// <param name="TravelMinutes">Average travel between two clients (δ).</param>
public sealed record VisitTimes(double StayMinutes, double TravelMinutes);

/// <summary>A slot of a concrete week where the supervisor can make rounds.</summary>
/// <param name="ShiftIndex">Shift of the week, from 0 (the shift that starts on Monday) to 6.</param>
/// <param name="ShiftDate">Date on which the shift starts.</param>
/// <param name="TimeSlotId">Company slot it comes from.</param>
/// <param name="StartsAt">Local start time.</param>
/// <param name="EndsAt">Local end time.</param>
/// <param name="Capacity">Rounds that fit in the slot (c_t), always above 0.</param>
public sealed record WeekSlot(int ShiftIndex, DateOnly ShiftDate, int TimeSlotId, DateTime StartsAt, DateTime EndsAt, int Capacity)
{
    /// <summary>ISO day of the week on which the slot starts (1 = Monday, 7 = Sunday), used for vulnerability.</summary>
    public int IsoDayOfWeek => StartsAt.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)StartsAt.DayOfWeek;
}

/// <summary>
/// Turns the configuration of a supervisor into the slots of one week. It lives in the model library so that the
/// web application and the simulator apply exactly the same rule. The week has seven shifts that start on Monday at
/// the shift start time; a round belongs to the shift in which it is scheduled.
/// </summary>
public static class WeekPlanner
{
    /// <summary>
    /// Slots of the week where the supervisor can make rounds: slots of service shifts, inside the shift, with a
    /// capacity above 0. Rest shifts and slots without capacity are left out, because no round can go there and
    /// they would only add pairs with a constant loss to the model.
    /// </summary>
    public static IReadOnlyList<WeekSlot> Build(
        DateOnly weekStart, ShiftPattern pattern, IReadOnlyList<SlotDefinition> slots, VisitTimes times)
    {
        if (weekStart.DayOfWeek != DayOfWeek.Monday)
        {
            throw new ArgumentException("The week must start on a Monday.", nameof(weekStart));
        }

        if (pattern.ShiftHours is < 1 or > 24 || pattern.ShiftsOn < 1 || pattern.ShiftsOff < 0)
        {
            throw new ArgumentException("Invalid shift pattern.", nameof(pattern));
        }

        if (times.StayMinutes < 0 || times.TravelMinutes < 0 || times.StayMinutes + times.TravelMinutes <= 0)
        {
            throw new ArgumentException("The average stay and travel must add up to more than 0 minutes.", nameof(times));
        }

        var result = new List<WeekSlot>();
        for (var shift = 0; shift < 7; shift++)
        {
            var shiftDate = weekStart.AddDays(shift);
            if (!IsServiceShift(shiftDate, pattern))
            {
                continue;
            }

            var shiftStart = shiftDate.ToDateTime(pattern.ShiftStartTime);
            var shiftEnd = shiftStart.AddHours(pattern.ShiftHours);

            foreach (var slot in slots.OrderBy(s => SlotStart(shiftStart, s.StartTime)))
            {
                var startsAt = SlotStart(shiftStart, slot.StartTime);
                var endsAt = startsAt.Add(Length(slot));
                if (endsAt > shiftEnd)
                {
                    continue;
                }

                var capacity = Capacity((int)Length(slot).TotalMinutes, slot.ReservedMinutes, times);
                if (capacity > 0)
                {
                    result.Add(new WeekSlot(shift, shiftDate, slot.TimeSlotId, startsAt, endsAt, capacity));
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Capacity of a slot: ⌊(length − reserved minutes) / (stay + travel)⌋. The parameters are declared assumptions
    /// until the company measures them.
    /// </summary>
    public static int Capacity(int slotMinutes, int reservedMinutes, VisitTimes times)
    {
        var available = slotMinutes - reservedMinutes;
        if (available <= 0)
        {
            return 0;
        }

        // The small margin avoids losing a round to floating-point error (for example 60 / 7.5 = 7.999999).
        return (int)Math.Floor(available / (times.StayMinutes + times.TravelMinutes) + 1e-9);
    }

    /// <summary>True when the shift that starts on the given date is a service shift of the supervisor.</summary>
    public static bool IsServiceShift(DateOnly shiftDate, ShiftPattern pattern)
    {
        var cycle = pattern.ShiftsOn + pattern.ShiftsOff;
        var offset = shiftDate.DayNumber - pattern.RotationAnchorDate.DayNumber;
        var position = ((offset % cycle) + cycle) % cycle;
        return position < pattern.ShiftsOn;
    }

    /// <summary>
    /// Builds the model input for one week. The vulnerability of each pair is given by the caller (in the
    /// application it comes from the profile of the property type, the day of the week and the slot).
    /// </summary>
    public static SchedulingProblem CreateProblem(
        IReadOnlyList<ClientInput> clients, IReadOnlyList<WeekSlot> slots, Func<int, WeekSlot, double> vulnerability)
    {
        var weights = new double[clients.Count, slots.Count];
        for (var i = 0; i < clients.Count; i++)
        {
            for (var j = 0; j < slots.Count; j++)
            {
                weights[i, j] = vulnerability(i, slots[j]);
            }
        }

        var inputs = slots.Select((slot, index) => new SlotInput(index, slot.ShiftIndex, slot.Capacity)).ToList();
        return new SchedulingProblem(clients, inputs, weights);
    }

    // A slot belongs to the shift in which its clock time first occurs: after midnight it is the next calendar day.
    private static DateTime SlotStart(DateTime shiftStart, TimeOnly startTime)
    {
        var startsAt = DateOnly.FromDateTime(shiftStart).ToDateTime(startTime);
        return startsAt < shiftStart ? startsAt.AddDays(1) : startsAt;
    }

    private static TimeSpan Length(SlotDefinition slot)
    {
        var length = slot.EndTime - slot.StartTime;
        return length <= TimeSpan.Zero ? length + TimeSpan.FromDays(1) : length;
    }
}
