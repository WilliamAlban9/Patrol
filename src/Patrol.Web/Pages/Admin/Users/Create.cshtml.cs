using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Patrol.Core;
using Patrol.Core.Users;

namespace Patrol.Web.Pages.Admin.Users;

public class CreateModel(UserService userService) : PageModel
{
    [BindProperty]
    public CreateInput Input { get; set; } = new();

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await userService.CreateAsync(new NewUser(
            Input.UserName, Input.FullName, Input.IdentityNumber, Input.Phone, Input.Email, Input.Role, Input.Password));
        if (!result.IsSuccess)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            return Page();
        }

        TempData["Message"] = $"Usuario {Input.UserName.Trim()} creado.";
        return RedirectToPage("Index");
    }

    public sealed class CreateInput
    {
        public string Role { get; set; } = Roles.Supervisor;

        [Required(ErrorMessage = "Ingrese el usuario.")]
        [StringLength(50, ErrorMessage = "Máximo 50 caracteres.")]
        public string UserName { get; set; } = string.Empty;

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

        [Required(ErrorMessage = "Ingrese la contraseña inicial.")]
        [MinLength(SignInService.MinimumPasswordLength, ErrorMessage = "La contraseña debe tener al menos 8 caracteres.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }
}
