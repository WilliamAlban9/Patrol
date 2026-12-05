using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Patrol.Core.Users;

namespace Patrol.Web.Pages.Admin.Users;

public class EditModel(UserService userService) : PageModel
{
    [BindProperty]
    public EditInput Input { get; set; } = new();

    public string UserName { get; private set; } = string.Empty;

    public string Role { get; private set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var user = await userService.GetAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        Show(user);
        Input = new EditInput
        {
            FullName = user.FullName,
            IdentityNumber = user.IdentityNumber,
            Phone = user.Phone,
            Email = user.Email,
            IsActive = user.IsActive,
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        var user = await userService.GetAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        Show(user);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var currentUserId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await userService.UpdateAsync(
            id, new UserChanges(Input.FullName, Input.IdentityNumber, Input.Phone, Input.Email, Input.IsActive), currentUserId);
        if (!result.IsSuccess)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            return Page();
        }

        TempData["Message"] = $"Usuario {user.UserName} actualizado.";
        return RedirectToPage("Index");
    }

    private void Show(UserDetails user)
    {
        UserName = user.UserName;
        Role = user.Role;
    }

    public sealed class EditInput
    {
        [Required(ErrorMessage = "Ingrese el nombre completo.")]
        [StringLength(150, ErrorMessage = "Máximo 150 caracteres.")]
        public string FullName { get; set; } = string.Empty;

        [StringLength(20, ErrorMessage = "Máximo 20 caracteres.")]
        public string? IdentityNumber { get; set; }

        [StringLength(20, ErrorMessage = "Máximo 20 caracteres.")]
        public string? Phone { get; set; }

        [EmailAddress(ErrorMessage = "Correo no válido.")]
        [StringLength(150, ErrorMessage = "Máximo 150 caracteres.")]
        public string? Email { get; set; }

        public bool IsActive { get; set; }
    }
}
