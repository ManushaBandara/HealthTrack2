
using System.Security.Claims;
using HealthTrack.Data;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Client")]
public class MyWorkoutsController : Controller
{
    private readonly ApplicationDbContext _context;

    public MyWorkoutsController(ApplicationDbContext context)
    {
        _context = context;
    }

    private async Task<ClientProfile?> GetCurrentClientAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return null;

        return await _context.ClientProfiles
            .FirstOrDefaultAsync(c => c.UserId == userId);
    }

    // GET: /MyWorkouts
    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? status)
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        var query = _context.ClientWorkoutPlans
            .Where(a => a.ClientProfileId == client.Id)
            .Include(a => a.WorkoutPlan)
                .ThenInclude(p => p.Exercises)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            query = query.Where(a =>
                a.WorkoutPlan.Title.Contains(search) ||
                a.WorkoutPlan.Goal.Contains(search) ||
                (a.WorkoutPlan.Description != null &&
                 a.WorkoutPlan.Description.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(status) && status != "All")
        {
            query = query.Where(a => a.Status == status);
        }

        ViewBag.Search = search;
        ViewBag.SelectedStatus = status ?? "All";

        ViewBag.ActiveCount = await _context.ClientWorkoutPlans
            .CountAsync(a =>
                a.ClientProfileId == client.Id &&
                a.Status == "Active");

        ViewBag.CompletedCount = await _context.ClientWorkoutPlans
            .CountAsync(a =>
                a.ClientProfileId == client.Id &&
                a.Status == "Completed");

        var assignments = await query
            .OrderByDescending(a => a.Status == "Active")
            .ThenByDescending(a => a.AssignedAt)
            .ToListAsync();

        return View(assignments);
    }

    // GET: /MyWorkouts/Details/5
    // The ID is the client's assignment ID, not an arbitrary plan ID.
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        var assignment = await _context.ClientWorkoutPlans
            .Where(a =>
                a.Id == id &&
                a.ClientProfileId == client.Id)
            .Include(a => a.WorkoutPlan)
                .ThenInclude(p => p.Exercises)
            .FirstOrDefaultAsync();

        if (assignment is null)
            return NotFound();

        return View(assignment);
    }

    // POST: /MyWorkouts/MarkCompleted/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkCompleted(int id)
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        var assignment = await _context.ClientWorkoutPlans
            .FirstOrDefaultAsync(a =>
                a.Id == id &&
                a.ClientProfileId == client.Id);

        if (assignment is null)
            return NotFound();

        if (assignment.Status != "Active")
        {
            TempData["Error"] =
                "Only active workout plans can be marked as completed.";

            return RedirectToAction(nameof(Details), new { id });
        }

        assignment.Status = "Completed";

        await _context.SaveChangesAsync();

        TempData["Success"] = "Workout plan marked as completed.";

        return RedirectToAction(nameof(Details), new { id });
    }
}