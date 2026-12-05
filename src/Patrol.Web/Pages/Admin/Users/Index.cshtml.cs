using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Patrol.Core.Users;

namespace Patrol.Web.Pages.Admin.Users;

public class IndexModel(UserService userService, TimeProvider clock) : PageModel
{
    public IReadOnlyList<UserDetails> Users { get; private set; } = [];

    [TempData]
    public string? Message { get; set; }

    public async Task OnGetAsync() => Users = await userService.ListAsync();

    public async Task<IActionResult> OnPostUnlockAsync(int id)
    {
        var result = await userService.UnlockAsync(id);
        Message = result.IsSuccess ? "Cuenta desbloqueada. La contraseña no cambió." : result.Error!.Message;
        return RedirectToPage();
    }

    /// <summary>Local end of the lockout, or null when the account is not locked.</summary>
    public DateTime? LockedUntil(UserDetails user) =>
        user.LockoutEndUtc is DateTime end && end > clock.GetUtcNow().UtcDateTime
            ? DateTime.SpecifyKind(end, DateTimeKind.Utc).ToLocalTime()
            : null;
}
