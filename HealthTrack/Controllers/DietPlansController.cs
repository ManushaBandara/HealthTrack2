
using System.Globalization;
using System.Security.Claims;
using HealthTrack.Data;
using HealthTrack.Models;
using HealthTrack.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Trainer")]
public class DietPlansController : Controller
{
    private readonly ApplicationDbContext _context;

    public DietPlansController(ApplicationDbContext context)
    {
        _context = context;
    }

    // ---------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------

    private async Task<TrainerProfile?> GetCurrentTrainerAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return null;

        return await _context.TrainerProfiles
            .FirstOrDefaultAsync(t => t.UserId == userId);
    }

    private async Task<DietPlan?> GetOwnedPlanAsync(
        int id,
        int trainerId)
    {
        return await _context.DietPlans
            .Include(p => p.Meals)
            .Include(p => p.Assignments)
                .ThenInclude(a => a.Client)
                    .ThenInclude(c => c.User)
            .FirstOrDefaultAsync(p =>
                p.Id == id &&
                p.TrainerProfileId == trainerId);
    }

    private async Task<bool> OwnsPlanAsync(
        int id,
        int trainerId)
    {
        return await _context.DietPlans.AnyAsync(p =>
            p.Id == id &&
            p.TrainerProfileId == trainerId);
    }

    private static string FormatMeals(
        IEnumerable<DietMeal> meals)
    {
        return string.Join(
            Environment.NewLine,
            meals.OrderBy(m => m.Order).Select(m =>
                string.Join(" | ",
                    m.MealType,
                    m.Name,
                    m.PortionSize ?? "",
                    m.Calories.ToString(CultureInfo.InvariantCulture),
                    m.ProteinGrams.ToString(CultureInfo.InvariantCulture),
                    m.CarbsGrams.ToString(CultureInfo.InvariantCulture),
                    m.FatGrams.ToString(CultureInfo.InvariantCulture),
                    m.Notes ?? "")));
    }

    private bool TryParseMeals(
        string? mealsText,
        out List<DietMeal> meals)
    {
        meals = new List<DietMeal>();

        if (string.IsNullOrWhiteSpace(mealsText))
            return true;

        var lines = mealsText
            .Split(
                new[] { "\r\n", "\n" },
                StringSplitOptions.RemoveEmptyEntries |
                StringSplitOptions.TrimEntries);

        if (lines.Length > 100)
        {
            ModelState.AddModelError(
                nameof(mealsText),
                "A diet plan cannot contain more than 100 meals.");

            return false;
        }

        var valid = true;
        var allowedMealTypes = new HashSet<string>(
            new[] { "Breakfast", "Lunch", "Dinner", "Snack" },
            StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < lines.Length; i++)
        {
            var lineNumber = i + 1;
            var fields = lines[i].Split('|')
                .Select(x => x.Trim())
                .ToArray();

            if (fields.Length < 7 || fields.Length > 8)
            {
                ModelState.AddModelError(
                    nameof(mealsText),
                    $"Line {lineNumber}: use Meal type | Name | Portion | Calories | Protein | Carbs | Fat | Optional notes.");

                valid = false;
                continue;
            }

            if (!allowedMealTypes.Contains(fields[0]))
            {
                ModelState.AddModelError(
                    nameof(mealsText),
                    $"Line {lineNumber}: meal type must be Breakfast, Lunch, Dinner, or Snack.");

                valid = false;
                continue;
            }

            if (string.IsNullOrWhiteSpace(fields[1]) ||
                fields[1].Length > 120)
            {
                ModelState.AddModelError(
                    nameof(mealsText),
                    $"Line {lineNumber}: meal name is required and must be 120 characters or fewer.");

                valid = false;
                continue;
            }

            if (fields[2].Length > 100)
            {
                ModelState.AddModelError(
                    nameof(mealsText),
                    $"Line {lineNumber}: portion size cannot exceed 100 characters.");

                valid = false;
                continue;
            }

            if (!int.TryParse(
                    fields[3],
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out var calories) ||
                calories < 0 ||
                !decimal.TryParse(
                    fields[4],
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out var protein) ||
                protein < 0 ||
                !decimal.TryParse(
                    fields[5],
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out var carbs) ||
                carbs < 0 ||
                !decimal.TryParse(
                    fields[6],
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out var fat) ||
                protein > 1000 ||
                carbs > 1000 ||
                fat > 1000)
            {
                ModelState.AddModelError(
                    nameof(mealsText),
                    $"Line {lineNumber}: enter valid non-negative calories and macro values (maximum 1000 g per macro). Use a dot for decimal values.");

                valid = false;
                continue;
            }

            var notes = fields.Length == 8
                ? fields[7]
                : null;

            if (notes?.Length > 500)
            {
                ModelState.AddModelError(
                    nameof(mealsText),
                    $"Line {lineNumber}: notes cannot exceed 500 characters.");

                valid = false;
                continue;
            }

            meals.Add(new DietMeal
            {
                MealType = allowedMealTypes.First(
                    t => t.Equals(
                        fields[0],
                        StringComparison.OrdinalIgnoreCase)),
                Name = fields[1],
                PortionSize = string.IsNullOrWhiteSpace(fields[2])
                    ? null
                    : fields[2],
                Calories = calories,
                ProteinGrams = protein,
                CarbsGrams = carbs,
                FatGrams = fat,
                Notes = string.IsNullOrWhiteSpace(notes)
                    ? null
                    : notes,
                Order = i
            });
        }

        return valid;
    }

    private async Task<DietPlanAssignmentViewModel>
        BuildAssignmentViewModelAsync(
            DietPlan plan,
            int trainerId)
    {

        var clients = await _context.ClientProfiles
            .Where(c => c.TrainerId == trainerId)
            .Include(c => c.User)
            .OrderBy(c => c.User.FullName)
            .ToListAsync();

        var assignedIds = plan.Assignments
            .Select(a => a.ClientProfileId)
            .ToHashSet();

        return new DietPlanAssignmentViewModel
        {
            DietPlanId = plan.Id,
            PlanTitle = plan.Title,
            Clients = clients.Select(c =>
                new DietPlanClientOption
                {
                    ClientProfileId = c.Id,
                    FullName = c.User.FullName,
                    Email = c.User.Email ?? "",
                    IsSelected = assignedIds.Contains(c.Id)
                }).ToList()
        };
    }

    // ---------------------------------------------------------
    // INDEX
    // GET: /DietPlans
    // ---------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> Index(string? search)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        var query = _context.DietPlans
            .Where(p => p.TrainerProfileId == trainer.Id)
            .Include(p => p.Meals)
            .Include(p => p.Assignments)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            query = query.Where(p =>
                p.Title.Contains(search) ||
                p.Goal.Contains(search) ||
                (p.Description != null &&
                 p.Description.Contains(search)));
        }

        ViewBag.Search = search;

        var plans = await query
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        return View(plans);
    }

    // ---------------------------------------------------------
    // CREATE
    // ---------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        ViewBag.MealsText = "";

        return View(new DietPlan
        {
            DurationWeeks = 4,
            DailyCalorieTarget = 2000
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        DietPlan model,
        string? MealsText)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        ModelState.Remove(nameof(DietPlan.Trainer));
        ModelState.Remove(nameof(DietPlan.Meals));
        ModelState.Remove(nameof(DietPlan.Assignments));

        model.TrainerProfileId = trainer.Id;
        model.CreatedAt = DateTime.UtcNow;

        var mealsValid = TryParseMeals(
            MealsText,
            out var meals);

        if (!ModelState.IsValid || !mealsValid)
        {
            ViewBag.MealsText = MealsText ?? "";
            return View(model);
        }

        model.Meals = meals;

        _context.DietPlans.Add(model);

        await _context.SaveChangesAsync();

        TempData["Success"] = "Diet plan created successfully.";

        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // DETAILS
    // ---------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        var plan = await GetOwnedPlanAsync(id, trainer.Id);

        if (plan is null)
            return NotFound();

        return View(plan);
    }

    // ---------------------------------------------------------
    // EDIT
    // ---------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        var plan = await GetOwnedPlanAsync(id, trainer.Id);

        if (plan is null)
            return NotFound();

        ViewBag.MealsText = FormatMeals(plan.Meals);

        return View(plan);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        DietPlan model,
        string? MealsText)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        if (id != model.Id)
            return BadRequest();

        var plan = await _context.DietPlans
            .Include(p => p.Meals)
            .FirstOrDefaultAsync(p =>
                p.Id == id &&
                p.TrainerProfileId == trainer.Id);

        if (plan is null)
            return NotFound();

        ModelState.Remove(nameof(DietPlan.Trainer));
        ModelState.Remove(nameof(DietPlan.Meals));
        ModelState.Remove(nameof(DietPlan.Assignments));
        ModelState.Remove(nameof(DietPlan.TrainerProfileId));

        var mealsValid = TryParseMeals(
            MealsText,
            out var meals);

        if (!ModelState.IsValid || !mealsValid)
        {
            ViewBag.MealsText = MealsText ?? "";
            return View(model);
        }

        // Update editable fields only. Preserve ownership and assignments.
        plan.Title = model.Title;
        plan.Goal = model.Goal;
        plan.Description = model.Description;
        plan.DurationWeeks = model.DurationWeeks;
        plan.DailyCalorieTarget = model.DailyCalorieTarget;
        plan.DailyProteinTarget = model.DailyProteinTarget;
        plan.DailyCarbsTarget = model.DailyCarbsTarget;
        plan.DailyFatTarget = model.DailyFatTarget;
        plan.DietaryPreference = model.DietaryPreference;
        plan.Instructions = model.Instructions;
        plan.UpdatedAt = DateTime.UtcNow;

        _context.DietMeals.RemoveRange(plan.Meals);
        plan.Meals = meals;

        await _context.SaveChangesAsync();

        TempData["Success"] = "Diet plan updated successfully.";

        return RedirectToAction(nameof(Details), new { id = plan.Id });
    }

    // ---------------------------------------------------------
    // ASSIGN TO CLIENTS
    // ---------------------------------------------------------

    [HttpGet]
    public async Task<IActionResult> Assign(int id)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        var plan = await GetOwnedPlanAsync(id, trainer.Id);

        if (plan is null)
            return NotFound();

        var model = await BuildAssignmentViewModelAsync(
            plan,
            trainer.Id);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(
        int id,
        DietPlanAssignmentViewModel model)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        if (id != model.DietPlanId)
            return BadRequest();

        var plan = await GetOwnedPlanAsync(id, trainer.Id);

        if (plan is null)
            return NotFound();

        model.SelectedClientIds ??= new List<int>();


        var validClientIds = await _context.ClientProfiles
            .Where(c => c.TrainerId == trainer.Id)
            .Select(c => c.Id)
            .ToListAsync();

        var validIds = validClientIds.ToHashSet();
        var selectedIds = model.SelectedClientIds.ToHashSet();

        if (selectedIds.Any(clientId => !validIds.Contains(clientId)))
        {
            ModelState.AddModelError(
                "",
                "One or more selected clients are not assigned to you.");

            var invalidModel = await BuildAssignmentViewModelAsync(
                plan,
                trainer.Id);

            invalidModel.SelectedClientIds = model.SelectedClientIds;

            foreach (var client in invalidModel.Clients)
            {
                client.IsSelected =
                    selectedIds.Contains(client.ClientProfileId);
            }

            return View(invalidModel);
        }

        var existingAssignments = await _context.ClientDietPlans
            .Where(a => a.DietPlanId == plan.Id)
            .ToListAsync();

        // Remove assignments that were unchecked.
        var assignmentsToRemove = existingAssignments
            .Where(a => !selectedIds.Contains(a.ClientProfileId))
            .ToList();

        _context.ClientDietPlans.RemoveRange(assignmentsToRemove);

        var existingIds = existingAssignments
            .Select(a => a.ClientProfileId)
            .ToHashSet();


        // Add new assignments and notify each newly assigned client.
        var now = DateTime.UtcNow;

        foreach (var clientId in selectedIds.Except(existingIds))
        {
            _context.ClientDietPlans.Add(new ClientDietPlan
            {
                DietPlanId = plan.Id,
                ClientProfileId = clientId,
                AssignedAt = now,
                Status = "Active"
            });

            _context.ClientNotifications.Add(new ClientNotification
            {
                ClientProfileId = clientId,
                Title = "New diet plan assigned",
                Message = $"Your trainer assigned you the diet plan '{plan.Title}'.",
                Type = "DietPlan",
                IsRead = false,
                CreatedAt = now
            });
        }


        await _context.SaveChangesAsync();

        TempData["Success"] = "Diet plan assignments updated.";

        return RedirectToAction(nameof(Details), new { id = plan.Id });
    }

    // ---------------------------------------------------------
    // REMOVE ONE CLIENT ASSIGNMENT
    // ---------------------------------------------------------

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAssignment(int id)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        var assignment = await _context.ClientDietPlans
            .Include(a => a.DietPlan)
            .FirstOrDefaultAsync(a =>
                a.Id == id &&
                a.DietPlan.TrainerProfileId == trainer.Id);

        if (assignment is null)
            return NotFound();

        var planId = assignment.DietPlanId;

        _context.ClientDietPlans.Remove(assignment);

        await _context.SaveChangesAsync();

        TempData["Success"] = "Client removed from the diet plan.";

        return RedirectToAction(nameof(Details), new { id = planId });
    }

    // ---------------------------------------------------------
    // DELETE PLAN
    // ---------------------------------------------------------

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        var plan = await _context.DietPlans
            .FirstOrDefaultAsync(p =>
                p.Id == id &&
                p.TrainerProfileId == trainer.Id);

        if (plan is null)
            return NotFound();

        // Related meals and assignments use cascade-delete relationships
        // configured in ApplicationDbContext.
        _context.DietPlans.Remove(plan);

        await _context.SaveChangesAsync();

        TempData["Success"] = "Diet plan deleted successfully.";

        return RedirectToAction(nameof(Index));
    }
}