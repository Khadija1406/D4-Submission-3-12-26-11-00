using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using PulseMvc.Data;
using PulseMvc.Data.Migrations;
using PulseMvc.Data.Seed;
using PulseMvc.Hubs;
using PulseMvc.Identity;
using PulseMvc.Models;
using PulseMvc.Repositories;
using PulseMvc.Repositories.Interfaces;
using PulseMvc.Services;

var builder = WebApplication.CreateBuilder(args);

// ----------------------------------------------------
// 1. Database Connection Factory, Migrations & Seeding (Native ADO.NET)
// ----------------------------------------------------
builder.Services.Configure<DemoAccountOptions>(
    builder.Configuration.GetSection(DemoAccountOptions.SectionName));
builder.Services.AddSingleton<IDbConnectionFactory, SqliteConnectionFactory>();
builder.Services.AddScoped<DapperContext>();
builder.Services.AddScoped<IMigrationRunner, MigrationRunner>();
builder.Services.AddScoped<IDemoDataSeeder, DemoDataSeeder>();
builder.Services.AddScoped<DatabaseSeeder>();

// ----------------------------------------------------
// 2. Generic & Specialized Repositories (Native ADO.NET)
// ----------------------------------------------------
builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
builder.Services.AddScoped<IProblemRepository, ProblemRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IRoleRepository, RoleRepository>();

// ----------------------------------------------------
// 3. In-Memory Cache, Sessions & SignalR
// ----------------------------------------------------
builder.Services.AddMemoryCache();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddScoped<IPulseCacheService, PulseCacheService>();

builder.Services.AddSession(options =>
{
    options.Cookie.Name = ".Pulse.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = TimeSpan.FromMinutes(60);
});

builder.Services.AddSignalR();

// ----------------------------------------------------
// 4. ASP.NET Core Identity & Authorization
// ----------------------------------------------------
builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();
builder.Services.AddTransient<IUserStore<ApplicationUser>, DapperUserStore>();
builder.Services.AddTransient<IRoleStore<IdentityRole>, DapperRoleStore>();

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    // Password settings strictly enforcing minimum 8 characters
    options.Password.RequireDigit = false;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = false;
})
.AddDefaultTokenProviders();

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("WorkspaceAccess", policy => policy.RequireAuthenticatedUser());
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = ".Pulse.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/Login";
    options.SlidingExpiration = true;
    options.Events = new CookieAuthenticationEvents
    {
        OnRedirectToLogin = ctx =>
        {
            var isApi = ctx.Request.Path.StartsWithSegments("/Problems")
                     || ctx.Request.Path.StartsWithSegments("/Workspace")
                     || ctx.Request.Path.StartsWithSegments("/hubs")
                     || ctx.Request.Path.Equals("/Account/CurrentUser", StringComparison.OrdinalIgnoreCase)
                     || ctx.Request.Headers["X-Requested-With"] == "XMLHttpRequest"
                     || ctx.Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);

            if (isApi)
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }

            ctx.Response.Redirect("/#login");
            return Task.CompletedTask;
        },
        OnRedirectToAccessDenied = ctx =>
        {
            var isApi = ctx.Request.Path.StartsWithSegments("/Problems")
                     || ctx.Request.Path.StartsWithSegments("/Workspace")
                     || ctx.Request.Path.StartsWithSegments("/hubs")
                     || ctx.Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            if (isApi)
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }

            ctx.Response.Redirect("/#login");
            return Task.CompletedTask;
        }
    };
});

// Azure App Service / Reverse Proxy support
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

// ----------------------------------------------------
// 5. MVC Framework & Controllers with Views
// ----------------------------------------------------
builder.Services.AddControllersWithViews()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = null;
    });

var app = builder.Build();

// ----------------------------------------------------
// 6. Automatic Migrations and Database Seeding on Startup
// ----------------------------------------------------
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    try
    {
        logger.LogInformation("Executing database migrations...");
        var migrator = services.GetRequiredService<IMigrationRunner>();
        await migrator.RunMigrationsAsync();

        if (args.Contains("--seed-demo", StringComparer.OrdinalIgnoreCase))
        {
            var demoSeeder = services.GetRequiredService<IDemoDataSeeder>();
            await demoSeeder.SeedDemoAccountAsync();
            logger.LogInformation("Demo account seeding completed (--seed-demo).");
            return;
        }

        logger.LogInformation("Seeding database with roles and configured demo account...");
        var seeder = services.GetRequiredService<DatabaseSeeder>();
        await seeder.SeedAsync();
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "An error occurred during database migration or seeding.");
    }
}

// ----------------------------------------------------
// 7. HTTP Request Pipeline
// ----------------------------------------------------
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_HTTPS_PORT")))
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();

app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapHub<PulseNotificationHub>("/hubs/notifications");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
