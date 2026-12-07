using System.Data;
using Dapper;
using Patrol.Core.Schedules;

namespace Patrol.Data.Schedules;

/// <summary>Weekly schedules through stored procedures (scripts 0025 to 0037).</summary>
public sealed class ScheduleRepository(StoredProcedureExecutor executor) : IScheduleRepository
{
    public async Task<SchedulingInputs> GetInputsAsync(int supervisorId)
    {
        var parameters = new { SupervisorId = supervisorId };
        var pattern = await executor.QuerySingleOrDefaultAsync<ShiftPatternRow>("dbo.spGetSupervisorShiftPattern", parameters);
        var slots = await executor.QueryAsync<SupervisorSlotRow>("dbo.spGetSupervisorTimeSlots", parameters);
        var clients = await executor.QueryAsync<SchedulableClient>("dbo.spGetSupervisorClients", parameters);
        var vulnerability = await executor.QueryAsync<VulnerabilityRow>("dbo.spGetVulnerabilityProfiles");
        return new SchedulingInputs(pattern, slots, clients, vulnerability);
    }

    public Task<IReadOnlyList<WeekScheduleStatus>> GetWeekStatusAsync(DateTime weekStartDate) =>
        executor.QueryAsync<WeekScheduleStatus>("dbo.spGetWeekSchedules", new { WeekStartDate = weekStartDate });

    public async Task<int> SaveDraftAsync(ScheduleDraft draft) =>
        await executor.QuerySingleOrDefaultAsync<int>(
            "dbo.spSaveScheduleDraft",
            new
            {
                draft.SupervisorId,
                draft.WeekStartDate,
                draft.IsElastic,
                draft.DeficitTotal,
                draft.Diagnostic,
                draft.MaxAttackerUtility,
                draft.RandomSeed,
                draft.SolveMilliseconds,
                draft.LexStages,
                draft.Tolerance,
                draft.GeneratedByUserId,
                Clients = ClientsTable(draft.Clients).AsTableValuedParameter("dbo.ScheduleClientRows"),
                Slots = SlotsTable(draft.Slots).AsTableValuedParameter("dbo.ScheduleSlotRows"),
                Coverage = CoverageTable(draft.Coverage).AsTableValuedParameter("dbo.CoverageRows"),
            });

    public async Task<ScheduleView?> GetViewAsync(int scheduleId)
    {
        var header = await executor.QuerySingleOrDefaultAsync<ScheduleHeader>("dbo.spGetWeeklySchedule", new { Id = scheduleId });
        if (header is null)
        {
            return null;
        }

        var parameters = new { WeeklyScheduleId = scheduleId };
        var slots = await executor.QueryAsync<ScheduleSlotView>("dbo.spGetScheduleSlots", parameters);
        var rounds = await executor.QueryAsync<ScheduledRoundView>("dbo.spGetScheduleSelectedRounds", parameters);
        var clients = await executor.QueryAsync<ScheduleClientView>("dbo.spGetScheduleClients", parameters);
        return new ScheduleView(header, slots, rounds, clients);
    }

    public async Task<bool> ApproveElasticAsync(int scheduleId, int userId) =>
        await executor.QuerySingleOrDefaultAsync<int>("dbo.spApproveElasticSchedule", new { Id = scheduleId, UserId = userId }) == 1;

    public async Task<bool> PublishAsync(int scheduleId, int userId) =>
        await executor.QuerySingleOrDefaultAsync<int>("dbo.spPublishSchedule", new { Id = scheduleId, UserId = userId }) == 1;

    // Table-valued parameters: the whole draft is saved in one call and one transaction.
    private static DataTable ClientsTable(IEnumerable<DraftClient> rows)
    {
        var table = new DataTable();
        table.Columns.Add("ClientId", typeof(int));
        table.Columns.Add("PropertyTypeId", typeof(int));
        table.Columns.Add("RiskLevel", typeof(byte));
        table.Columns.Add("ContractedRounds", typeof(byte));
        table.Columns.Add("ScheduledRounds", typeof(byte));
        foreach (var row in rows)
        {
            table.Rows.Add(row.ClientId, row.PropertyTypeId, (byte)row.RiskLevel, (byte)row.ContractedRounds, (byte)row.ScheduledRounds);
        }

        return table;
    }

    private static DataTable SlotsTable(IEnumerable<DraftSlot> rows)
    {
        var table = new DataTable();
        table.Columns.Add("SlotIndex", typeof(int));
        table.Columns.Add("ShiftDate", typeof(DateTime));
        table.Columns.Add("TimeSlotId", typeof(int));
        table.Columns.Add("StartsAt", typeof(DateTime));
        table.Columns.Add("EndsAt", typeof(DateTime));
        table.Columns.Add("Capacity", typeof(short));
        foreach (var row in rows)
        {
            table.Rows.Add(row.SlotIndex, row.ShiftDate, row.TimeSlotId, row.StartsAt, row.EndsAt, (short)row.Capacity);
        }

        return table;
    }

    private static DataTable CoverageTable(IEnumerable<DraftCoverage> rows)
    {
        var table = new DataTable();
        table.Columns.Add("SlotIndex", typeof(int));
        table.Columns.Add("ClientId", typeof(int));
        table.Columns.Add("Probability", typeof(double));
        table.Columns.Add("IsSelected", typeof(bool));
        foreach (var row in rows)
        {
            table.Rows.Add(row.SlotIndex, row.ClientId, row.Probability, row.IsSelected);
        }

        return table;
    }
}
