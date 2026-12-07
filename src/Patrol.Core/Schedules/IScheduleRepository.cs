namespace Patrol.Core.Schedules;

/// <summary>Access to the weekly schedules. Implemented in Patrol.Data with stored procedures.</summary>
public interface IScheduleRepository
{
    Task<SchedulingInputs> GetInputsAsync(int supervisorId);

    Task<IReadOnlyList<WeekScheduleStatus>> GetWeekStatusAsync(DateTime weekStartDate);

    /// <summary>Saves the draft, replacing a previous draft of the same supervisor and week. Returns its identifier.</summary>
    Task<int> SaveDraftAsync(ScheduleDraft draft);

    /// <summary>Header, slots, selected rounds and client copy of a schedule; null if it does not exist.</summary>
    Task<ScheduleView?> GetViewAsync(int scheduleId);

    /// <summary>Records the approval of an elastic draft. Returns false if it is not an elastic draft.</summary>
    Task<bool> ApproveElasticAsync(int scheduleId, int userId);

    /// <summary>Creates the rounds of the selected pairs and marks the schedule as published. Returns false if it cannot be published.</summary>
    Task<bool> PublishAsync(int scheduleId, int userId);
}
