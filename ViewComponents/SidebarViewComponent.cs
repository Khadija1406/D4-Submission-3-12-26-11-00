using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PulseMvc.Models;
using PulseMvc.Models.ViewModels;

namespace PulseMvc.ViewComponents;

public class SidebarViewComponent : ViewComponent
{
    private readonly UserManager<ApplicationUser> _userManager;

    public SidebarViewComponent(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var vm = new SidebarViewModel();
        if (HttpContext.User.Identity?.IsAuthenticated == true)
        {
            var userId = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            ApplicationUser? user = !string.IsNullOrEmpty(userId)
                ? await _userManager.FindByIdAsync(userId)
                : await _userManager.GetUserAsync(HttpContext.User);

            if (user != null)
            {
                var displayName = !string.IsNullOrWhiteSpace(user.FullName)
                    ? user.FullName
                    : (!string.IsNullOrWhiteSpace(user.UserName) && !user.UserName.Contains('@')
                        ? user.UserName
                        : "Friend");

                var initials = string.Concat(displayName
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(w => char.ToUpperInvariant(w[0]))
                    .Take(2));

                vm.IsAuthenticated = true;
                vm.DisplayName = displayName;
                vm.Email = user.Email ?? string.Empty;
                vm.Initials = string.IsNullOrEmpty(initials) ? "F" : initials;
            }
        }

        return View(vm);
    }
}
