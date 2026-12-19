
using System.Security.Claims;
using HealthTrack.Data;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Trainer")]
public class TrainerClientsController : Controller
{
    private readonly ApplicationDbContext _context;

    public TrainerClientsController(ApplicationDbContext context)
    {
        _context = context;
    }

    private async Task<TrainerProfile?> GetCurrentTrainerAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return null;

        return await _context.TrainerProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.UserId == userId);
    }

    [Authorize(Roles = "Trainer")]
    [HttpGet]
    public IActionResult AuthRoleTest()
    {
        return Content(
            $"Role authorization passed. User: {User.Identity?.Name}");
    }

    public async Task<IActionResult> Index(string? search, int page = 1)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer == null)
        {
            return View("NoTrainerProfile");
        }

        page = Math.Max(1, page);

        const int pageSize = 10;

        var query = _context.ClientProfiles
            .AsNoTracking()
            .Where(c => c.TrainerId == trainer.Id)
            .Include(c => c.User)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            query = query.Where(c =>
                c.User.FullName.Contains(search) ||
                (c.User.Email != null && c.User.Email.Contains(search)));
        }

        var totalClients = await query.CountAsync();

        var totalPages = (int)Math.Ceiling(totalClients / (double)pageSize);

        // Prevent requests for pages beyond the final result page.
        if (totalPages > 0)
            page = Math.Min(page, totalPages);
        else
            page = 1;

        var clients = await query
            .OrderBy(c => c.User.FullName)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var model = new TrainerClientsViewModel
        {
            Search = search ?? "",
            Page = page,
            PageSize = pageSize,
            TotalClients = totalClients,
            TotalPages = totalPages,
            ClientsWithHeight = await _context.ClientProfiles
                .CountAsync(c =>
                    c.TrainerId == trainer.Id &&
                    c.HeightCm != null),
            Clients = clients
        };

        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer == null)
            return View("NoTrainerProfile");

        var client = await _context.ClientProfiles
            .AsNoTracking()
            .Include(c => c.User)
            .FirstOrDefaultAsync(c =>
                c.Id == id &&
                c.TrainerId == trainer.Id);

        if (client == null)
            return NotFound();

        // Get latest progress entry
        var latestProgress = await _context.ClientProgressEntries
            .AsNoTracking()
            .Where(p => p.ClientProfileId == client.Id)
            .OrderByDescending(p => p.RecordedAt)
            .ThenByDescending(p => p.Id)
            .FirstOrDefaultAsync();

        // Get all progress entries for history
        var progressEntries = await _context.ClientProgressEntries
            .AsNoTracking()
            .Where(p => p.ClientProfileId == client.Id)
            .OrderByDescending(p => p.RecordedAt)
            .ThenByDescending(p => p.Id)
            .ToListAsync();

        // Get assigned workout plans
        var workoutPlans = await _context.ClientWorkoutPlans
            .AsNoTracking()
            .Include(w => w.WorkoutPlan)
            .Where(w => w.ClientProfileId == client.Id)
            .OrderByDescending(w => w.AssignedAt)
            .ToListAsync();

        // Get assigned diet plans
        var dietPlans = await _context.ClientDietPlans
            .AsNoTracking()
            .Include(d => d.DietPlan)
            .Where(d => d.ClientProfileId == client.Id)
            .OrderByDescending(d => d.AssignedAt)
            .ToListAsync();

        // Calculate BMI if we have height and latest weight
        decimal? bmi = null;
        if (latestProgress?.HeightCm.HasValue == true && latestProgress?.WeightKg > 0)
        {
            var heightM = latestProgress.HeightCm.Value / 100m;
            bmi = latestProgress.WeightKg / (heightM * heightM);
        }
        else if (client.HeightCm.HasValue && latestProgress?.WeightKg > 0)
        {
            var heightM = client.HeightCm.Value / 100m;
            bmi = latestProgress.WeightKg / (heightM * heightM);
        }

        // Pass data to view via ViewBag
        ViewBag.LatestProgress = latestProgress;
        ViewBag.ProgressEntries = progressEntries;
        ViewBag.WorkoutPlans = workoutPlans;
        ViewBag.DietPlans = dietPlans;
        ViewBag.BMI = bmi;

        return View(client);
    }
}