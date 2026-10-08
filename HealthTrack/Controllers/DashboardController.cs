using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HealthTrack.Controllers;

[Authorize]
public class DashboardController : Controller
{
    public IActionResult Index()
    {
        if (User.IsInRole("Admin"))
        {
            return RedirectToAction(nameof(Admin));
        }

        if (User.IsInRole("Trainer"))
        {
            return RedirectToAction(nameof(Trainer));
        }

        return RedirectToAction(nameof(Client));
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Admin()
    {
        return View();
    }

    [Authorize(Roles = "Trainer")]
    public IActionResult Trainer()
    {
        return View();
    }

    [Authorize(Roles = "Client")]
    public IActionResult Client()
    {
        return View();
    }
}