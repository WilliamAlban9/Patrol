using Microsoft.AspNetCore.Authentication.Cookies;
using Patrol.Core;
using Patrol.Core.Clients;
using Patrol.Core.Configuration;
using Patrol.Core.Rounds;
using Patrol.Core.Schedules;
using Patrol.Core.Users;
using Patrol.Data;
using Patrol.Data.Clients;
using Patrol.Data.Configuration;
using Patrol.Data.Rounds;
using Patrol.Data.Schedules;
using Patrol.Data.Users;
using Patrol.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Patrol")
    ?? throw new InvalidOperationException("Connection string 'Patrol' is not configured.");

builder.Services.AddSingleton(new SqlConnectionFactory(connectionString));
builder.Services.AddSingleton<StoredProcedureExecutor>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<SignInService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<ICatalogRepository, CatalogRepository>();
builder.Services.AddScoped<IClientRepository, ClientRepository>();
builder.Services.AddScoped<ClientService>();
builder.Services.AddScoped<IScheduleRepository, ScheduleRepository>();
builder.Services.AddScoped<ScheduleService>();
builder.Services.AddScoped<IRoundRepository, RoundRepository>();
builder.Services.AddScoped<RoundService>();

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
        options.Cookie.Name = "Patrol.Auth";
        options.Cookie.HttpOnly = true;
        // Only over HTTPS (also on localhost in development) and not sent on requests started by other sites.
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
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

// First administrator of a new installation. The password is read from configuration outside the repository
// (user secrets in development, an environment variable in an installation) and is used only while there are
// no users.
var initialAdmin = app.Configuration.GetSection("InitialAdmin");
if (!string.IsNullOrWhiteSpace(initialAdmin["Password"]))
{
    using var scope = app.Services.CreateScope();
    var authentication = scope.ServiceProvider.GetRequiredService<SignInService>();
    var created = await authentication.EnsureInitialAdminAsync(
        initialAdmin["UserName"] ?? "admin", initialAdmin["FullName"] ?? "Administrador", initialAdmin["Password"]!);
    if (created)
    {
        app.Logger.LogInformation("Initial administrator created.");
    }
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
