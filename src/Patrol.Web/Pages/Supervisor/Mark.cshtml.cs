using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Patrol.Core.Rounds;

namespace Patrol.Web.Pages.Supervisor;

public class MarkModel(RoundService roundService) : PageModel
{
    [BindProperty]
    public MarkInput Input { get; set; } = new();

    public SupervisorRound Round { get; private set; } = null!;

    public bool IsLate { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var result = await roundService.GetRoundToMarkAsync(SupervisorId(), id);
        if (!result.IsSuccess)
        {
            TempData["ErrorMessage"] = result.Error!.Message;
            return RedirectToPage("Rounds");
        }

        Round = result.Value!;
        IsLate = roundService.Now() > Round.EndsAt;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        var result = await roundService.MarkAsync(SupervisorId(), id, Input.ToLocation());
        if (result.IsSuccess)
        {
            TempData["Message"] = "Ronda registrada.";
        }
        else
        {
            TempData["ErrorMessage"] = result.Error!.Message;
        }

        return RedirectToPage("Rounds");
    }

    private int SupervisorId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>
    /// Location fields filled by the browser. They are read as text with invariant culture, so the decimal point
    /// does not depend on the regional settings of the server.
    /// </summary>
    public sealed class MarkInput
    {
        public bool LocationAvailable { get; set; }

        public string? Latitude { get; set; }

        public string? Longitude { get; set; }

        public string? Accuracy { get; set; }

        public long? CapturedAtMs { get; set; }

        public MarkLocation ToLocation()
        {
            DateTime? captured = CapturedAtMs is long ms && ms > 0
                ? DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime
                : null;
            if (!LocationAvailable || !TryParse(Latitude, out var lat) || !TryParse(Longitude, out var lon))
            {
                return MarkLocation.Unavailable with { CapturedAtUtc = captured };
            }

            decimal? accuracy = TryParse(Accuracy, out var acc) ? Math.Min(Math.Round(acc, 1), 9_999_999m) : null;
            return new MarkLocation(true, Math.Round(lat, 6), Math.Round(lon, 6), accuracy, captured);
        }

        private static bool TryParse(string? text, out decimal value) =>
            decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
