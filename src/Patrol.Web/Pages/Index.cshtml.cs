using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Patrol.Core;

namespace Patrol.Web.Pages;

/// <summary>Sends each authenticated user to the start page of their role.</summary>
public class IndexModel : PageModel
{
    public IActionResult OnGet()
    {
        if (User.IsInRole(Roles.Admin))
        {
            return RedirectToPage("/Admin/Index");
        }

        if (User.IsInRole(Roles.Supervisor))
        {
            return RedirectToPage("/Supervisor/Rounds");
        }

        return RedirectToPage("/Account/AccessDenied");
    }
}
