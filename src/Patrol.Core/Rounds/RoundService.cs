using Patrol.Core.Schedules;
using Patrol.Scheduling;

namespace Patrol.Core.Rounds;

/// <summary>
/// The supervisor's side of the schedule (RF-20 to RF-22). The supervisor sees only the rounds of the shift in progress
/// and the pending rounds of earlier shifts of the same week, never later shifts or the weekly schedule: if the
/// pattern were known by whoever makes the rounds, the model would lose its purpose. A round cannot be marked before
/// its slot starts; a mark after the slot ends is accepted within the week and stores its delay.
/// </summary>
public sealed class RoundService(IRoundRepository rounds, TimeProvider clock)
{
    public static readonly Error NotFound = new("rounds.not_found", "La ronda no existe.");
    public static readonly Error AlreadyMarked = new("rounds.marked", "Esta ronda ya está marcada.");
    public static readonly Error WeekClosed = new("rounds.week_closed", "La semana de esta ronda ya terminó.");
    public static readonly Error FutureShift = new("rounds.future", "Esta ronda es de un turno posterior.");

    public DateTime Now() => clock.GetLocalNow().DateTime;

    public async Task<SupervisorShiftView> GetMyRoundsAsync(int supervisorId)
    {
        var now = Now();
        var pattern = await rounds.GetShiftPatternAsync(supervisorId);
        if (pattern is null)
        {
            return new SupervisorShiftView(now, null, null, [], []);
        }

        var shiftDate = ShiftDateAt(now, pattern);
        var shiftStart = shiftDate.ToDateTime(TimeOnly.FromTimeSpan(pattern.ShiftStartTime));
        var shiftEnd = shiftStart.AddHours(pattern.ShiftHours);
        var onDuty = WeekPlanner.IsServiceShift(shiftDate, ToPattern(pattern)) && now < shiftEnd;

        // The week is seven shifts from Monday at the shift start time, so it is the week of the current shift date.
        var weekRounds = await rounds.GetRoundsAsync(supervisorId, ScheduleService.MondayOf(shiftDate).ToDateTime(TimeOnly.MinValue));
        var shiftDateTime = shiftDate.ToDateTime(TimeOnly.MinValue);
        var pending = weekRounds.Where(r => r.ShiftDate < shiftDateTime && !r.IsMarked).OrderBy(r => r.StartsAt).ToList();
        var current = onDuty ? weekRounds.Where(r => r.ShiftDate == shiftDateTime).OrderBy(r => r.StartsAt).ToList() : new List<SupervisorRound>();

        return new SupervisorShiftView(now, onDuty ? shiftStart : null, onDuty ? shiftEnd : null, pending, current);
    }

    public async Task<Result<SupervisorRound>> GetRoundToMarkAsync(int supervisorId, int roundId)
    {
        var round = await rounds.GetRoundAsync(roundId, supervisorId);
        if (round is null)
        {
            return Result<SupervisorRound>.Failure(NotFound);
        }

        var error = await CheckMarkableAsync(supervisorId, round, Now());
        return error is null ? Result<SupervisorRound>.Success(round) : Result<SupervisorRound>.Failure(error);
    }

    public async Task<Result> MarkAsync(int supervisorId, int roundId, MarkLocation location)
    {
        var round = await rounds.GetRoundAsync(roundId, supervisorId);
        if (round is null)
        {
            return Result.Failure(NotFound);
        }

        var now = Now();
        var error = await CheckMarkableAsync(supervisorId, round, now);
        if (error is not null)
        {
            return Result.Failure(error);
        }

        // Delay counted from the end of the assigned slot; zero when marked within the slot.
        var delay = now > round.EndsAt ? (int)Math.Floor((now - round.EndsAt).TotalMinutes) : 0;
        var stored = await rounds.CreateMarkAsync(roundId, supervisorId, delay, Clean(location));
        return stored ? Result.Success() : Result.Failure(AlreadyMarked);
    }

    private async Task<Error?> CheckMarkableAsync(int supervisorId, SupervisorRound round, DateTime now)
    {
        if (round.IsMarked)
        {
            return AlreadyMarked;
        }

        var pattern = await rounds.GetShiftPatternAsync(supervisorId);
        if (pattern is null)
        {
            return NotFound;
        }

        var shiftDate = ShiftDateAt(now, pattern);
        var roundShift = DateOnly.FromDateTime(round.ShiftDate);
        if (ScheduleService.MondayOf(roundShift) != ScheduleService.MondayOf(shiftDate))
        {
            return roundShift < shiftDate ? WeekClosed : FutureShift;
        }

        if (roundShift > shiftDate)
        {
            return FutureShift;
        }

        if (now < round.StartsAt)
        {
            var day = round.StartsAt.ToString("dddd d", System.Globalization.CultureInfo.GetCultureInfo("es-EC"));
            return new Error("rounds.not_started", $"Esta ronda se puede marcar desde el {day} a las {round.StartsAt:HH:mm}.");
        }

        return null;
    }

    // The location is stored as the browser gives it; values out of range are treated as not available.
    private static MarkLocation Clean(MarkLocation location) =>
        location.Available
        && location.Latitude is >= -90 and <= 90
        && location.Longitude is >= -180 and <= 180
        && location.AccuracyMeters is null or >= 0
            ? location
            : MarkLocation.Unavailable with { CapturedAtUtc = location.CapturedAtUtc };

    // Date on which the shift that contains the given moment started (before the start time it is the previous day).
    private static DateOnly ShiftDateAt(DateTime now, ShiftPatternRow pattern) =>
        DateOnly.FromDateTime(now - pattern.ShiftStartTime);

    private static ShiftPattern ToPattern(ShiftPatternRow row) => new(
        TimeOnly.FromTimeSpan(row.ShiftStartTime), row.ShiftHours, DateOnly.FromDateTime(row.RotationAnchorDate), row.ShiftsOn, row.ShiftsOff);
}
