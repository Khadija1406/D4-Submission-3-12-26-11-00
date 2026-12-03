using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PulseMvc.Data.Seed;
using PulseMvc.Models;
using PulseMvc.Models.ViewModels;

namespace PulseMvc.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly DatabaseSeeder _seeder;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        DatabaseSeeder seeder,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _seeder = seeder;
        _logger = logger;
    }

    private static string ResolveDisplayName(ApplicationUser user)
    {
        if (!string.IsNullOrWhiteSpace(user.FullName))
            return user.FullName;
        if (!string.IsNullOrWhiteSpace(user.UserName) && !user.UserName.Contains('@'))
            return user.UserName;
        return "Friend";
    }

    private void PopulateUserSession(ApplicationUser user, string displayName)
    {
        HttpContext.Session.SetString("Pulse.UserId", user.Id);
        HttpContext.Session.SetString("Pulse.UserName", displayName);
        HttpContext.Session.SetString("Pulse.UserEmail", user.Email ?? string.Empty);
        HttpContext.Session.SetString("Pulse.LastLogin", DateTime.UtcNow.ToString("o"));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (string.IsNullOrWhiteSpace(model.Password) || model.Password.Length < 8)
        {
            ModelState.AddModelError(nameof(model.Password), "Password must be at least 8 characters long.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var identifier = model.Email.Trim();
        var user = await _userManager.FindByEmailAsync(identifier)
                   ?? await _userManager.FindByNameAsync(identifier);
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "No account was found with that email or username. Please sign up first.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: false);
        if (result.Succeeded)
        {
            var displayName = ResolveDisplayName(user);
            PopulateUserSession(user, displayName);
            return LocalRedirect(returnUrl ?? "/#dashboard");
        }

        ModelState.AddModelError(string.Empty, "Incorrect password. Please verify your password and try again.");
        return View(model);
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> LoginAjax([FromBody] LoginViewModel model)
    {
        if (model == null || string.IsNullOrWhiteSpace(model.Password) || model.Password.Length < 8)
        {
            return Json(new { success = false, message = "Password must be at least 8 characters long." });
        }

        if (string.IsNullOrWhiteSpace(model.Email))
        {
            return Json(new { success = false, message = "Please enter your username or email address." });
        }

        var identifier = model.Email.Trim();
        var user = await _userManager.FindByEmailAsync(identifier)
                   ?? await _userManager.FindByNameAsync(identifier);
        if (user == null)
        {
            return Json(new { success = false, message = "No account found with this email or username. Please sign up first." });
        }

        var result = await _signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: false);
        if (result.Succeeded)
        {
            var displayName = ResolveDisplayName(user);
            PopulateUserSession(user, displayName);
            var roles = await _userManager.GetRolesAsync(user);

            return Json(new
            {
                success = true,
                message = $"Welcome back, {displayName}!",
                user = new
                {
                    id = user.Id,
                    name = displayName,
                    email = user.Email,
                    roles
                }
            });
        }

        return Json(new { success = false, message = "Incorrect password. Please verify your password and try again." });
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (string.IsNullOrWhiteSpace(model.Password) || model.Password.Length < 8)
        {
            ModelState.AddModelError(nameof(model.Password), "Password must be at least 8 characters long.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var cleanEmail = model.Email.Trim();
        var cleanName = model.Name.Trim();

        var existingUser = await _userManager.FindByEmailAsync(cleanEmail);
        if (existingUser != null)
        {
            ModelState.AddModelError(string.Empty, "An account with this email already exists.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString("D"),
            UserName = cleanEmail,
            NormalizedUserName = cleanEmail.ToUpperInvariant(),
            Email = cleanEmail,
            NormalizedEmail = cleanEmail.ToUpperInvariant(),
            FullName = cleanName,
            EmailConfirmed = true,
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, "User");
            await _seeder.InitializeNewUserAsync(user.Id);
            await _signInManager.SignInAsync(user, isPersistent: false);
            PopulateUserSession(user, cleanName);
            return LocalRedirect(returnUrl ?? "/#dashboard");
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return View(model);
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> RegisterAjax([FromBody] RegisterViewModel model)
    {
        if (model == null || string.IsNullOrWhiteSpace(model.Password) || model.Password.Length < 8)
        {
            return Json(new { success = false, message = "Password must be at least 8 characters long." });
        }

        if (!ModelState.IsValid)
        {
            var errors = string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return Json(new { success = false, message = errors });
        }

        var cleanEmail = model.Email.Trim();
        var cleanName = model.Name.Trim();

        var existingUser = await _userManager.FindByEmailAsync(cleanEmail);
        if (existingUser != null)
        {
            return Json(new { success = false, message = "An account with this email address already exists." });
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString("D"),
            UserName = cleanEmail,
            NormalizedUserName = cleanEmail.ToUpperInvariant(),
            Email = cleanEmail,
            NormalizedEmail = cleanEmail.ToUpperInvariant(),
            FullName = cleanName,
            EmailConfirmed = true,
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, "User");
            await _seeder.InitializeNewUserAsync(user.Id);
            await _signInManager.SignInAsync(user, isPersistent: false);

            var displayName = ResolveDisplayName(user);
            PopulateUserSession(user, displayName);

            return Json(new
            {
                success = true,
                message = $"Welcome to Pulse, {displayName}! Your workspace is ready.",
                user = new
                {
                    id = user.Id,
                    name = displayName,
                    email = user.Email,
                    roles = new[] { "User" }
                }
            });
        }

        var errorMsg = string.Join(", ", result.Errors.Select(e => e.Description));
        return Json(new { success = false, message = errorMsg });
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        HttpContext.Session.Clear();
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    public async Task<IActionResult> LogoutAjax()
    {
        HttpContext.Session.Clear();
        await _signInManager.SignOutAsync();
        return Json(new { success = true, message = "Logged out successfully." });
    }

    [HttpGet]
    public async Task<IActionResult> CurrentUser()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            var user = await _userManager.GetUserAsync(User)
                       ?? await _userManager.FindByNameAsync(User.Identity.Name ?? "");
            if (user != null)
            {
                var displayName = ResolveDisplayName(user);
                if (string.IsNullOrEmpty(HttpContext.Session.GetString("Pulse.UserId")))
                {
                    PopulateUserSession(user, displayName);
                }

                return Json(new
                {
                    isAuthenticated = true,
                    user = new
                    {
                        id = user.Id,
                        name = displayName,
                        email = user.Email,
                        sessionStarted = HttpContext.Session.GetString("Pulse.LastLogin")
                    }
                });
            }
        }

        return Json(new { isAuthenticated = false });
    }
}
