using Microsoft.AspNetCore.Mvc;
using PulseMvc.Models.ViewModels;

namespace PulseMvc.ViewComponents;

public class TopbarViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(string currentCrumb = "Overview")
    {
        var end = DateTime.Now;
        var start = end.AddDays(-6);
        var dateLabel = start.Month == end.Month
            ? $"{start:MMM d}–{end:d}, {end:yyyy}"
            : $"{start:MMM d}–{end:MMM d}, {end:yyyy}";

        var vm = new TopbarViewModel
        {
            BreadcrumbRoot = "My workspace",
            CurrentCrumb = currentCrumb,
            DateRangeLabel = dateLabel
        };

        return View(vm);
    }
}
