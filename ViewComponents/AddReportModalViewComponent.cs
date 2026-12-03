using Microsoft.AspNetCore.Mvc;

namespace PulseMvc.ViewComponents;

public class AddReportModalViewComponent : ViewComponent
{
    public IViewComponentResult Invoke()
    {
        return View();
    }
}
