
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
    public async Task<IActionResult> Admin()
    {
        var now = DateTime.UtcNow;
        var currentMonth = new DateTime(now.Year, now.Month, 1);
        var firstMonth = currentMonth.AddMonths(-5);

        // Fetch users by Identity role.
        var clientUsers = await _userManager.GetUsersInRoleAsync("Client");
        var trainerUsers = await _userManager.GetUsersInRoleAsync("Trainer");
        var adminUsers = await _userManager.GetUsersInRoleAsync("Admin");

        var clientIds = clientUsers.Select(u => u.Id).ToHashSet();
        var trainerIds = trainerUsers.Select(u => u.Id).ToHashSet();
        var adminIds = adminUsers.Select(u => u.Id).ToHashSet();

        // Count actual database records.
        var totalUsers = await _context.Users.CountAsync();

        var activeTrainers = await _context.TrainerProfiles
            .AsNoTracking()
            .CountAsync(t => trainerIds.Contains(t.UserId));

        var assignedClients = await _context.ClientProfiles
            .AsNoTracking()
            .CountAsync(c => c.TrainerId != null);

        var unassignedClients = await _context.ClientProfiles
            .AsNoTracking()
            .CountAsync(c => c.TrainerId == null);

        var currentTime = DateTime.Now;

        var totalAppointments = await _context.Appointments
            .AsNoTracking()
            .CountAsync();

        var upcomingAppointments = await _context.Appointments
            .AsNoTracking()
            .CountAsync(a =>
                a.StartTime >= currentTime &&
                (a.Status == "Pending" || a.Status == "Approved"));

        // Build the six-month registration chart.
        var monthlyRegistrations = await _context.Users
            .AsNoTracking()
            .Where(u =>
                u.CreatedAt >= firstMonth &&
                u.CreatedAt < currentMonth.AddMonths(1))
            .GroupBy(u => new { u.CreatedAt.Year, u.CreatedAt.Month })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                Count = g.Count()
            })
            .ToListAsync();

        var monthlyCounts = monthlyRegistrations.ToDictionary(
            x => (x.Year, x.Month),
            x => x.Count);

        var registrationLabels = new List<string>();
        var registrationCounts = new List<int>();

        for (var i = 0; i < 6; i++)
        {
            var month = firstMonth.AddMonths(i);

            registrationLabels.Add(month.ToString("MMM"));

            registrationCounts.Add(
                monthlyCounts.TryGetValue((month.Year, month.Month), out var count)
                    ? count
                    : 0);
        }

        // Get recent registrations.
        var recentUsers = await _context.Users
            .AsNoTracking()
            .OrderByDescending(u => u.CreatedAt)
            .Take(6)
            .ToListAsync();

        var recentRegistrations = recentUsers.Select(user =>
        {
            var role = adminIds.Contains(user.Id) ? "Admin"
                : trainerIds.Contains(user.Id) ? "Trainer"
                : clientIds.Contains(user.Id) ? "Client"
                : "User";

            return new AdminRecentRegistrationViewModel
            {
                FullName = string.IsNullOrWhiteSpace(user.FullName)
                    ? user.Email ?? "Unknown user"
                    : user.FullName,
                Email = user.Email ?? "",
                Role = role,
                CreatedAt = user.CreatedAt
            };
        }).ToList();

        var model = new AdminDashboardViewModel
        {
            TotalUsers = totalUsers,
            ActiveTrainers = activeTrainers,
            RegisteredClients = clientUsers.Count,
            TotalAppointments = totalAppointments,
            UpcomingAppointments = upcomingAppointments,
            AssignedClients = assignedClients,
            UnassignedClients = unassignedClients,

            RegistrationLabels = registrationLabels,
            RegistrationCounts = registrationCounts,
            TotalRegistrationsInPeriod = registrationCounts.Sum(),

            ClientCount = clientUsers.Count,
            TrainerCount = trainerUsers.Count,
            AdminCount = adminUsers.Count,

            RecentRegistrations = recentRegistrations
        };

        return View(model);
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

        var client = await _context.ClientProfiles
            .AsNoTracking()
            .Include(c => c.Trainer)
                .ThenInclude(t => t!.User)
            .FirstOrDefaultAsync(c => c.UserId == userId);

        var model = new ClientDashboardViewModel
        {
            FullName = user.FullName,
            TrainerName = client?.Trainer?.User?.FullName
                ?? "No trainer assigned",
            TrainerSpecialization = client?.Trainer?.Specialization
        };

        // A client profile is required for client-specific records.
        if (client != null)
        {
            var now = DateTime.UtcNow;
            var oneMonthAgo = now.AddMonths(-1);

            // Latest recorded weight.
            var latestProgress = await _context.ClientProgressEntries
                .AsNoTracking()
                .Where(p => p.ClientProfileId == client.Id)
                .OrderByDescending(p => p.RecordedAt)
                .ThenByDescending(p => p.Id)
                .FirstOrDefaultAsync();

            if (latestProgress != null)
            {
                model.CurrentWeightKg = latestProgress.WeightKg;

                // Compare with the latest entry from at least one month ago.
                var previousProgress = await _context.ClientProgressEntries
                    .AsNoTracking()
                    .Where(p =>
                        p.ClientProfileId == client.Id &&
                        p.RecordedAt <= oneMonthAgo)
                    .OrderByDescending(p => p.RecordedAt)
                    .ThenByDescending(p => p.Id)
                    .FirstOrDefaultAsync();

                if (previousProgress != null)
                {
                    model.MonthlyWeightChangeKg =
                        latestProgress.WeightKg - previousProgress.WeightKg;
                }

                // BMI = weight in kg / (height in metres squared).
                // Check height from latest progress entry first, then fall back to client profile
                decimal? heightCm = latestProgress.HeightCm ?? client.HeightCm;
                
                if (heightCm is > 0)
                {
                    var heightMetres = heightCm.Value / 100m;

                    model.BMI = Math.Round(
                        latestProgress.WeightKg /
                        (heightMetres * heightMetres), 1);
                }
            }

            // Workout plan counts.
            model.ActiveWorkoutPlanCount =
                await _context.ClientWorkoutPlans
                    .CountAsync(a =>
                        a.ClientProfileId == client.Id &&
                        a.Status == "Active");

            model.CompletedWorkoutPlanCount =
                await _context.ClientWorkoutPlans
                    .CountAsync(a =>
                        a.ClientProfileId == client.Id &&
                        a.Status == "Completed");

            // Diet plan counts.
            model.ActiveDietPlanCount =
                await _context.ClientDietPlans
                    .CountAsync(a =>
                        a.ClientProfileId == client.Id &&
                        a.Status == "Active");

            // Most recently assigned active diet plan, including its meals.
            var activeDietAssignment = await _context.ClientDietPlans
                .AsNoTracking()
                .Where(a =>
                    a.ClientProfileId == client.Id &&
                    a.Status == "Active")
                .Include(a => a.DietPlan)
                    .ThenInclude(p => p.Meals)
                .OrderByDescending(a => a.AssignedAt)
                .FirstOrDefaultAsync();

            if (activeDietAssignment?.DietPlan is { } dietPlan)
            {
                model.DietPlanTitle = dietPlan.Title;
                model.DailyCalorieTarget = dietPlan.DailyCalorieTarget;

                model.Meals = dietPlan.Meals
                    .OrderBy(m => m.Order)
                    .Select(m => new ClientDashboardMealViewModel
                    {
                        MealType = m.MealType,
                        Name = m.Name,
                        Calories = m.Calories,
                        PortionSize = m.PortionSize
                    })
                    .ToList();

                model.PlannedMealCalories =
                    model.Meals.Sum(m => m.Calories);
            }

            // The client's next appointment that has not been cancelled,
            // rejected or completed.
            var nextAppointment = await _context.Appointments
                .AsNoTracking()
                .Where(a =>
                    a.ClientProfileId == client.Id &&
                    a.StartTime >= now &&
                    a.Status != "Cancelled" &&
                    a.Status != "Rejected" &&
                    a.Status != "Completed")
                .Include(a => a.Trainer)
                    .ThenInclude(t => t.User)
                .OrderBy(a => a.StartTime)
                .FirstOrDefaultAsync();

            if (nextAppointment != null)
            {
                model.NextAppointmentDate = nextAppointment.StartTime;
                model.NextAppointmentTrainerName =
                    nextAppointment.Trainer?.User?.FullName;
                model.NextAppointmentStatus = nextAppointment.Status;
            }
        }

        // Keep these for any existing parts of the view that still use ViewBag.
        ViewBag.FullName = user.FullName;
        ViewBag.Email = user.Email;
        ViewBag.Role = "Client";
        ViewBag.TrainerName = model.TrainerName;

        return View(model);
    }

}