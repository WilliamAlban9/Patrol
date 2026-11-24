using Microsoft.AspNetCore.Authentication.Cookies;
using Patrol.Core;
using Patrol.Data;
using Patrol.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Patrol")
    ?? throw new InvalidOperationException("Connection string 'Patrol' is not configured.");

builder.Services.AddSingleton(new SqlConnectionFactory(connectionString));
builder.Services.AddSingleton<StoredProcedureExecutor>();

// Cookie authentication: a single web application serves both roles, so no tokens are needed.
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Admin, policy => policy.RequireRole(Roles.Admin))
    .AddPolicy(Policies.Supervisor, policy => policy.RequireRole(Roles.Supervisor));

// Access is enforced by folder on the server; hiding a menu entry is only presentation.
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Admin", Policies.Admin);
    options.Conventions.AuthorizeFolder("/Supervisor", Policies.Supervisor);
    options.Conventions.AuthorizePage("/Index");
    options.Conventions.AllowAnonymousToFolder("/Account");
});

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:UpgradeOnStartup"))
{
    DatabaseMigrator.Upgrade(connectionString);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();

app.Run();
