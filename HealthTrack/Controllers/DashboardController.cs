
using System.Security.Claims;
using HealthTrack.Data;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _context;

    public DashboardController(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext context)
    {
        _userManager = userManager;
        _context = context;
    }

    public IActionResult Index()
    {
        if (User.IsInRole("Admin"))
            return RedirectToAction(nameof(Admin));

        if (User.IsInRole("Trainer"))
            return RedirectToAction(nameof(Trainer));

        return RedirectToAction(nameof(Client));
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Admin()
    {
        return View();
    }

    [Authorize(Roles = "Trainer")]
    public async Task<IActionResult> Trainer()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return RedirectToAction("Login", "Account");

        var user = await _userManager.FindByIdAsync(userId);

        if (user == null)
            return RedirectToAction("Login", "Account");

        var model = new TrainerDashboardViewModel
        {
            FullName = user.FullName,
            Email = user.Email ?? ""
        };

        var trainer = await _context.TrainerProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.UserId == userId);

        // A trainer account may exist before its profile is created.
        if (trainer == null)
            return View(model);

        model.Specialization = trainer.Specialization;
        model.Bio = trainer.Bio;

        var now = DateTime.Now;
        var today = now.Date;
        var tomorrow = today.AddDays(1);

        var clientsQuery = _context.ClientProfiles
            .AsNoTracking()
            .Where(c => c.TrainerId == trainer.Id);

        model.TotalClients = await clientsQuery.CountAsync();

        model.Clients = await clientsQuery
            .Include(c => c.User)
            .OrderBy(c => c.User.FullName)
            .Take(6)
            .ToListAsync();

        var appointmentsQuery = _context.Appointments
            .AsNoTracking()
            .Where(a => a.TrainerProfileId == trainer.Id);

        model.TodayAppointments = await appointmentsQuery
            .CountAsync(a =>
                a.StartTime >= today &&
                a.StartTime < tomorrow &&
                (a.Status == "Pending" || a.Status == "Approved"));

        model.PendingAppointments = await appointmentsQuery
            .CountAsync(a => a.Status == "Pending");

        model.UpcomingAppointments = await appointmentsQuery
            .CountAsync(a =>
                a.StartTime >= now &&
                (a.Status == "Pending" || a.Status == "Approved"));

        model.CompletedAppointments = await appointmentsQuery
            .CountAsync(a => a.Status == "Completed");

        model.TodaySchedule = await appointmentsQuery
            .Where(a =>
                a.StartTime >= today &&
                a.StartTime < tomorrow &&
                (a.Status == "Pending" || a.Status == "Approved"))
            .Include(a => a.Client)
                .ThenInclude(c => c.User)
            .OrderBy(a => a.StartTime)
            .Take(8)
            .ToListAsync();

        model.UpcomingSchedule = await appointmentsQuery
            .Where(a =>
                a.StartTime >= now &&
                (a.Status == "Pending" || a.Status == "Approved"))
            .Include(a => a.Client)
                .ThenInclude(c => c.User)
            .OrderBy(a => a.StartTime)
            .Take(5)
            .ToListAsync();

        model.RecentAppointments = await appointmentsQuery
            .Include(a => a.Client)
                .ThenInclude(c => c.User)
            .OrderByDescending(a => a.StartTime)
            .Take(5)
            .ToListAsync();

        return View(model);
    }

    [Authorize(Roles = "Client")]
    public async Task<IActionResult> Client()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return RedirectToAction("Login", "Account");

        var user = await _userManager.FindByIdAsync(userId);

        if (user == null)
            return RedirectToAction("Login", "Account");

        ViewBag.FullName = user.FullName;
        ViewBag.Email = user.Email;
        ViewBag.Role = "Client";

        return View();
    }
}