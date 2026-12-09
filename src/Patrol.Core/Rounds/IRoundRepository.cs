using Patrol.Core.Schedules;

namespace Patrol.Core.Rounds;

/// <summary>Rounds and marks of a supervisor. Implemented in Patrol.Data; every query filters by the supervisor.</summary>
public interface IRoundRepository
{
    Task<ShiftPatternRow?> GetShiftPatternAsync(int supervisorId);

    /// <summary>Rounds of the published schedule of the supervisor for the week (empty if not published).</summary>
    Task<IReadOnlyList<SupervisorRound>> GetRoundsAsync(int supervisorId, DateTime weekStartDate);

    /// <summary>One round, only if it belongs to the supervisor.</summary>
    Task<SupervisorRound?> GetRoundAsync(int roundId, int supervisorId);

    /// <summary>Stores the mark. Returns false if the round was already marked or does not belong to the supervisor.</summary>
    Task<bool> CreateMarkAsync(int roundId, int supervisorId, int delayMinutes, MarkLocation location);
}
