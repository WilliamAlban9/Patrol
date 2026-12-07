using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Patrol.Core.Schedules;

namespace Patrol.Web.Pages.Admin.Schedules;

public class DetailsModel(ScheduleService scheduleService) : PageModel
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-EC");

    public ScheduleView View { get; private set; } = null!;

    [TempData]
    public string? Message { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    /// <summary>Service shifts of the week (dates on which they start), the columns of the grid.</summary>
    public IReadOnlyList<DateTime> Shifts { get; private set; } = [];

    /// <summary>Company slots in the order they occur within a shift, the rows of the grid.</summary>
    public IReadOnlyList<(int TimeSlotId, string Name)> Rows { get; private set; } = [];

    /// <summary>A draft can be regenerated or published while its week has not ended.</summary>
    public bool CanChange { get; private set; }

    public string WeekValue => View.Header.WeekStartDate.ToString("yyyy-MM-dd");

    public string WeekText =>
        $"{View.Header.WeekStartDate.ToString("d 'de' MMMM", Culture)} al {View.Header.WeekStartDate.AddDays(7).ToString("d 'de' MMMM", Culture)}";

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var view = await scheduleService.GetViewAsync(id);
        if (view is null)
        {
            return NotFound();
        }

        View = view;
        Shifts = view.Slots.Select(s => s.ShiftDate).Distinct().Order().ToList();
        Rows = view.Slots
            .GroupBy(s => (s.TimeSlotId, s.SlotName))
            .OrderBy(g => g.Min(s => s.StartsAt - s.ShiftDate))
            .Select(g => (g.Key.TimeSlotId, g.Key.SlotName))
            .ToList();
        CanChange = DateOnly.FromDateTime(view.Header.WeekStartDate) >= scheduleService.CurrentWeek();
        return Page();
    }

    public IEnumerable<ScheduledRoundView> RoundsIn(DateTime shift, int timeSlotId)
    {
        var slot = View.Slots.FirstOrDefault(s => s.ShiftDate == shift && s.TimeSlotId == timeSlotId);
        return slot is null ? Enumerable.Empty<ScheduledRoundView>() : View.Rounds.Where(r => r.ScheduleSlotId == slot.ScheduleSlotId);
    }

    public int RoundsOfShift(DateTime shift)
    {
        var slotIds = View.Slots.Where(s => s.ShiftDate == shift).Select(s => s.ScheduleSlotId).ToHashSet();
        return View.Rounds.Count(r => slotIds.Contains(r.ScheduleSlotId));
    }

    public string ShiftLabel(DateTime shift) => shift.ToString("ddd d", Culture);

    public async Task<IActionResult> OnPostApproveAsync(int id)
    {
        var result = await scheduleService.ApproveElasticAsync(id, CurrentUserId());
        SetMessage(result, "Calendario elástico aprobado. Ya se puede publicar.");
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostPublishAsync(int id)
    {
        var result = await scheduleService.PublishAsync(id, CurrentUserId());
        SetMessage(result, "Calendario publicado. El supervisor ya ve sus rondas.");
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostRegenerateAsync(int id)
    {
        var view = await scheduleService.GetViewAsync(id);
        if (view is null)
        {
            return NotFound();
        }

        var result = await scheduleService.GenerateAsync(
            view.Header.SupervisorId, DateOnly.FromDateTime(view.Header.WeekStartDate), CurrentUserId());
        if (!result.IsSuccess)
        {
            ErrorMessage = result.Error!.Message;
            return RedirectToPage(new { id });
        }

        Message = "Calendario regenerado con un nuevo sorteo.";
        return RedirectToPage(new { id = result.Value });
    }

    private void SetMessage(Patrol.Core.Result result, string success)
    {
        if (result.IsSuccess)
        {
            Message = success;
        }
        else
        {
            ErrorMessage = result.Error!.Message;
        }
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
