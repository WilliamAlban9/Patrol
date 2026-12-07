using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Patrol.Core.Schedules;

namespace Patrol.Web.Pages.Admin.Schedules;

public class IndexModel(ScheduleService scheduleService) : PageModel
{
    // Weeks offered: the two previous ones (only to consult), the current one and the next four.
    private const int WeeksBack = 2;
    private const int WeeksAhead = 4;

    [BindProperty(SupportsGet = true)]
    public DateOnly? Week { get; set; }

    [TempData]
    public string? Message { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public DateOnly SelectedWeek { get; private set; }

    public string SelectedWeekText => SelectedWeek.ToString("yyyy-MM-dd");

    public bool IsPastWeek { get; private set; }

    public IReadOnlyList<SelectListItem> Weeks { get; private set; } = [];

    public IReadOnlyList<WeekScheduleStatus> Supervisors { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var current = scheduleService.CurrentWeek();
        var first = current.AddDays(-7 * WeeksBack);
        var last = current.AddDays(7 * WeeksAhead);
        var requested = Week is DateOnly week ? ScheduleService.MondayOf(week) : current;
        SelectedWeek = requested < first || requested > last ? current : requested;
        IsPastWeek = SelectedWeek < current;

        var culture = CultureInfo.GetCultureInfo("es-EC");
        Weeks = Enumerable.Range(-WeeksBack, WeeksBack + WeeksAhead + 1)
            .Select(offset => current.AddDays(7 * offset))
            .Select(monday => new SelectListItem(
                $"{monday.ToString("d 'de' MMMM", culture)} al {monday.AddDays(7).ToString("d 'de' MMMM", culture)}"
                    + (monday == current ? " (en curso)" : monday < current ? " (anterior)" : ""),
                monday.ToString("yyyy-MM-dd"),
                selected: monday == SelectedWeek))
            .ToList();
        Supervisors = await scheduleService.GetWeekAsync(SelectedWeek);
    }

    public async Task<IActionResult> OnPostGenerateAsync(int supervisorId, DateOnly week)
    {
        var result = await scheduleService.GenerateAsync(supervisorId, week, CurrentUserId());
        if (result.IsSuccess)
        {
            Message = "Calendario generado como borrador.";
        }
        else
        {
            ErrorMessage = result.Error!.Message;
        }

        return RedirectToPage(new { week = week.ToString("yyyy-MM-dd") });
    }

    public async Task<IActionResult> OnPostGenerateAllAsync(DateOnly week)
    {
        var results = await scheduleService.GenerateAllAsync(week, CurrentUserId());
        Message = $"Calendarios generados: {results.Count(r => r.Result.IsSuccess)} de {results.Count}.";
        var errors = results.Where(r => !r.Result.IsSuccess).Select(r => $"{r.Supervisor}: {r.Result.Error!.Message}").ToList();
        if (errors.Count > 0)
        {
            ErrorMessage = string.Join(" · ", errors);
        }

        return RedirectToPage(new { week = week.ToString("yyyy-MM-dd") });
    }

    public async Task<IActionResult> OnPostPublishAllStrictAsync(DateOnly week)
    {
        var published = await scheduleService.PublishAllStrictAsync(week, CurrentUserId());
        Message = published == 0
            ? "No había calendarios estrictos en borrador para publicar."
            : $"Calendarios estrictos publicados: {published}.";
        return RedirectToPage(new { week = week.ToString("yyyy-MM-dd") });
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
