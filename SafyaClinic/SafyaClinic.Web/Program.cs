using Microsoft.EntityFrameworkCore;
using SafyaClinic.Application.DependencyInjection;
using SafyaClinic.Domain.Interfaces.Repositories;
using SafyaClinic.Infrastructure.Data;
using SafyaClinic.Infrastructure.DependencyInjection;
using SafyaClinic.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authentication.Cookies;
using SafyaClinic.Web.Services.Files;
using SafyaClinic.Application.Security;
using SafyaClinic.Web.Security;
using SafyaClinic.Web.Startup;
using SafyaClinic.Application.Common;
using System.Security.Claims;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;
using SafyaClinic.Application.Common.Auditing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);


// ── Logging (F3a): readable console + daily JSON files in App_Data/logs ──
// Set in code because hosted sites keep their own appsettings.json.
builder.Host.UseSerilog((context, services, logger) => logger
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command",
        context.HostingEnvironment.IsDevelopment() ? LogEventLevel.Information : LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} (request {RequestId}, user {UserId}){NewLine}{Exception}")
    .WriteTo.File(
        new CompactJsonFormatter(),
        Path.Combine(context.HostingEnvironment.ContentRootPath, "App_Data", "logs", "safya-.json"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 31,
        fileSizeLimitBytes: 20 * 1024 * 1024,
        rollOnFileSizeLimit: true));

// ── MVC ──────────────────────────────────────────────────────
builder.Services.AddControllersWithViews();

// ── Language (F9): English by default, Arabic labels on request; Western digits always ──
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.Configure<RequestLocalizationOptions>(SafyaClinic.Web.Localization.AppCultures.Configure);
// M7b: messages for values that can't be read (a word in a number field) follow the language too.
builder.Services.AddSingleton<Microsoft.Extensions.Options.IConfigureOptions<Microsoft.AspNetCore.Mvc.MvcOptions>, SafyaClinic.Web.Localization.ValidationMessages>();

// ── Infrastructure (DbContext + UnitOfWork) ──────────────────
builder.Services.AddInfrastructure(builder.Configuration);

// ── Application services ─────────────────────────────────────
builder.Services.AddApplication(builder.Configuration);

// ── Generic repository (used directly in some places) ────────
builder.Services.AddScoped(typeof(IRepository<>), typeof(GenericRepository<>));

// ── Cookie authentication ─────────────────────────────────────
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath        = "/Auth/Login";
        options.LogoutPath       = "/Auth/Logout";
        options.AccessDeniedPath = "/Auth/AccessDenied";
        options.ExpireTimeSpan   = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.Name      = "SafyaClinic.Auth";
        options.Cookie.HttpOnly  = true;
        options.Cookie.SameSite  = SameSiteMode.Strict;
        options.Events.OnValidatePrincipal = SessionValidator.ValidateAsync;   // S6
    });

// ── Authorization ────────────────────────────────────────────
builder.Services.AddAuthorization();
// Permissions (F4b): "perm:<code>" policies are built on demand and checked against the user's groups.
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionHandler>();
builder.Services.AddScoped<ICurrentPermissions, CurrentPermissions>();
// ── Attachment storage (S3): outside wwwroot, never served statically ──
var storageRoot = Path.Combine(
    builder.Environment.ContentRootPath,
    builder.Configuration["FileStorage:BasePath"] ?? "App_Data/uploads");
var maxUploadBytes = builder.Configuration.GetValue<long?>("FileStorage:MaxFileSizeBytes") ?? 10 * 1024 * 1024;
builder.Services.AddSingleton<IFileStorage>(new LocalFileStorage(storageRoot, maxUploadBytes));


// ── Sign-in lockout (S5) ─────────────────────────────────────
builder.Services.AddSingleton(
    builder.Configuration.GetSection(LockoutSettings.SectionName).Get<LockoutSettings>() ?? new LockoutSettings());

// ── Clinic clock (F2): one time zone for "today" and every time shown ──
builder.Services.AddSingleton<IClinicClock>(new ClinicClock(ClinicClock.FindZone(
    builder.Configuration[ClinicClock.TimeZoneSettingKey] ?? ClinicClock.DefaultTimeZoneId)));

// ── Health check (F3a): GET /health → Healthy / Unhealthy ──
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

// ── Audit trail (F3b): saved together with the change it describes ──
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuditContext, HttpAuditContext>();
builder.Services.AddScoped<IAuditTrail, AuditTrail>();

// ── P9b: reservations never checked in become No show 24 hours after their appointment ──
builder.Services.AddHostedService<SafyaClinic.Web.Startup.NoShowSweeper>();

// ── Sign-in keys (D2a): kept in App_Data/keys so a restart or recycle on the host doesn't sign everyone
// out or break open forms. App_Data is never served, is git-ignored and survives publishing.
builder.Services.AddDataProtection()
    .SetApplicationName("SafyaClinic")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")));
// ── Pipeline ─────────────────────────────────────────────────
var app = builder.Build();

// Database: migrate only in Development (opt-in); elsewhere require the reviewed script (S8).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<SafyaDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseStartup");
    await DatabaseStartup.PrepareAsync(db, app.Environment, app.Configuration, logger);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// The old upload folder must never be served, even if files are left behind (S3).
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/uploads"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});

app.UseStaticFiles();

// One summary line per request (F3a); static files above are not logged.
app.UseSerilogRequestLogging(options =>
{
    options.EnrichDiagnosticContext = (diagnostics, http) =>
    {
        var userId = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is not null) diagnostics.Set("UserId", userId);
    };
});
app.UseRequestLocalization();   // F9: culture from the language cookie
app.UseRouting();
app.UseAuthentication();
app.UseMiddleware<UserLogScopeMiddleware>();   // F3a: user id on every log entry
app.UseAuthorization();

// A user whose password was reset must choose a new one before using the app (S5).
app.Use(async (context, next) =>
{
    if (context.User.HasClaim(AuthClaims.MustChangePassword, "true")
        && !context.Request.Path.StartsWithSegments("/Auth")
        && !context.Request.Path.StartsWithSegments("/Home/Error"))
    {
        context.Response.Redirect("/Auth/ChangePassword");
        return;
    }
    await next();
});
app.MapHealthChecks("/health");   // F3
// Default route: Home/Index redirects authenticated → Dashboard, guests → Login
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
