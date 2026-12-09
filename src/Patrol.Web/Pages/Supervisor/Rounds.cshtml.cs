using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Patrol.Core.Rounds;

namespace Patrol.Web.Pages.Supervisor;

public class RoundsModel(RoundService roundService) : PageModel
{
    public SupervisorShiftView View { get; private set; } = null!;

    [TempData]
    public string? Message { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task OnGetAsync() =>
        View = await roundService.GetMyRoundsAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!));
}
