
using System.Security.Claims;
using HealthTrack.Data;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Client")]
public class MyDietController : Controller
{
    private readonly ApplicationDbContext _context;

    public MyDietController(ApplicationDbContext context)
    {
        _context = context;
    }

    private async Task<ClientProfile?> GetCurrentClientAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
            return null;

        return await _context.ClientProfiles
            .FirstOrDefaultAsync(c => c.UserId == userId);
    }

    // GET: /MyDiet
    [HttpGet]
    public async Task<IActionResult> Index(
        string? search,
        string? status)
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        var query = _context.ClientDietPlans
            .Where(a => a.ClientProfileId == client.Id)
            .Include(a => a.DietPlan)
                .ThenInclude(p => p.Meals)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            query = query.Where(a =>
                a.DietPlan.Title.Contains(search) ||
                a.DietPlan.Goal.Contains(search) ||
                (a.DietPlan.Description != null &&
                 a.DietPlan.Description.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(status) && status != "All")
        {
            query = query.Where(a => a.Status == status);
        }

        ViewBag.Search = search;
        ViewBag.SelectedStatus = status ?? "All";

        ViewBag.ActiveCount = await _context.ClientDietPlans
            .CountAsync(a =>
                a.ClientProfileId == client.Id &&
                a.Status == "Active");

        ViewBag.CompletedCount = await _context.ClientDietPlans
            .CountAsync(a =>
                a.ClientProfileId == client.Id &&
                a.Status == "Completed");

        var assignments = await query
            .OrderByDescending(a => a.Status == "Active")
            .ThenByDescending(a => a.AssignedAt)
            .ToListAsync();

        return View(assignments);
    }

    // GET: /MyDiet/Details/5
    // id is the assignment ID, not an arbitrary diet-plan ID.
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        var assignment = await _context.ClientDietPlans
            .Where(a =>
                a.Id == id &&
                a.ClientProfileId == client.Id)
            .Include(a => a.DietPlan)
                .ThenInclude(p => p.Meals)
            .FirstOrDefaultAsync();

        if (assignment is null)
            return NotFound();

        return View(assignment);
    }

    // POST: /MyDiet/MarkCompleted/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkCompleted(int id)
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        var assignment = await _context.ClientDietPlans
            .FirstOrDefaultAsync(a =>
                a.Id == id &&
                a.ClientProfileId == client.Id);

        if (assignment is null)
            return NotFound();

        if (assignment.Status != "Active")
        {
            TempData["Error"] =
                "Only active diet plans can be marked as completed.";

            return RedirectToAction(nameof(Details), new { id });
        }

        assignment.Status = "Completed";

        await _context.SaveChangesAsync();

        TempData["Success"] = "Diet plan marked as completed.";

        return RedirectToAction(nameof(Details), new { id });
    }
}