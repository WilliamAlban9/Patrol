using Patrol.Core.Rounds;
using Patrol.Core.Schedules;

namespace Patrol.Data.Rounds;

/// <summary>Rounds and marks of a supervisor through stored procedures (scripts 0025 and 0039 to 0041).</summary>
public sealed class RoundRepository(StoredProcedureExecutor executor) : IRoundRepository
{
    public Task<ShiftPatternRow?> GetShiftPatternAsync(int supervisorId) =>
        executor.QuerySingleOrDefaultAsync<ShiftPatternRow>("dbo.spGetSupervisorShiftPattern", new { SupervisorId = supervisorId });

    public Task<IReadOnlyList<SupervisorRound>> GetRoundsAsync(int supervisorId, DateTime weekStartDate) =>
        executor.QueryAsync<SupervisorRound>("dbo.spGetSupervisorRounds", new { SupervisorId = supervisorId, WeekStartDate = weekStartDate });

    public Task<SupervisorRound?> GetRoundAsync(int roundId, int supervisorId) =>
        executor.QuerySingleOrDefaultAsync<SupervisorRound>("dbo.spGetSupervisorRound", new { RoundId = roundId, SupervisorId = supervisorId });

    public async Task<bool> CreateMarkAsync(int roundId, int supervisorId, int delayMinutes, MarkLocation location) =>
        await executor.QuerySingleOrDefaultAsync<int>(
            "dbo.spCreateRoundMark",
            new
            {
                RoundId = roundId,
                SupervisorId = supervisorId,
                CapturedAtUtc = location.CapturedAtUtc,
                DelayMinutes = delayMinutes,
                LocationAvailable = location.Available,
                location.Latitude,
                location.Longitude,
                location.AccuracyMeters,
            }) == 1;
}
