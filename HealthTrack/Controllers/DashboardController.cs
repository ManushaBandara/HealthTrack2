
using System.Security.Claims;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace HealthTrack.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;

    public DashboardController(
        UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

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
    public async Task<IActionResult> Client()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
        {
            return RedirectToAction("Login", "Account");
        }

        var user = await _userManager.FindByIdAsync(userId);

        if (user == null)
        {
            return RedirectToAction("Login", "Account");
        }

        ViewBag.FullName = user.FullName;
        ViewBag.Email = user.Email;
        ViewBag.Role = "Client";

        return View();
    }
}

