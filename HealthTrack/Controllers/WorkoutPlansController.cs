
using System.Security.Claims;
using HealthTrack.Data;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Trainer")]
public class WorkoutPlansController : Controller
{
    private readonly ApplicationDbContext _context;

    public WorkoutPlansController(ApplicationDbContext context)
    {
        _context = context;
    }

    private async Task<TrainerProfile?> GetCurrentTrainerAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
            return null;

        return await _context.TrainerProfiles
            .FirstOrDefaultAsync(t => t.UserId == userId);
    }

    private async Task<WorkoutPlan?> GetOwnedPlanAsync(
        int id,
        int trainerId)
    {
        return await _context.WorkoutPlans
            .Include(p => p.Exercises)
            .Include(p => p.Assignments)
                .ThenInclude(a => a.Client)
                    .ThenInclude(c => c.User)
            .FirstOrDefaultAsync(p =>
                p.Id == id &&
                p.TrainerProfileId == trainerId);
    }

    public async Task<IActionResult> Index(string? search)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer == null)
            return NotFound("Your trainer profile was not found.");

        var query = _context.WorkoutPlans
            .AsNoTracking()
            .Where(p => p.TrainerProfileId == trainer.Id);

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            query = query.Where(p =>
                p.Title.Contains(search) ||
                p.Goal.Contains(search) ||
                (p.Description != null &&
                 p.Description.Contains(search)));
        }

        ViewBag.Search = search ?? "";

        var plans = await query
            .Include(p => p.Exercises)
            .Include(p => p.Assignments)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        return View(plans);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new WorkoutPlanFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        WorkoutPlanFormViewModel model)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer == null)
            return NotFound("Your trainer profile was not found.");

        if (!IsValidDifficulty(model.DifficultyLevel))
        {
            ModelState.AddModelError(
                nameof(model.DifficultyLevel),
                "Select a valid difficulty level.");
        }

        var exercises = ParseExercises(
            model.ExercisesText,
            out var exerciseError);

        if (exerciseError != null)
        {
            ModelState.AddModelError(
                nameof(model.ExercisesText),
                exerciseError);
        }

        if (!ModelState.IsValid)
            return View(model);

        var plan = new WorkoutPlan
        {
            TrainerProfileId = trainer.Id,
            Title = model.Title.Trim(),
            Description = model.Description?.Trim(),
            Goal = model.Goal.Trim(),
            DifficultyLevel = model.DifficultyLevel,
            DurationWeeks = model.DurationWeeks,
            CreatedAt = DateTime.UtcNow,
            Exercises = exercises
        };

        _context.WorkoutPlans.Add(plan);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Workout plan created successfully.";

        return RedirectToAction(nameof(Details), new { id = plan.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer == null)
            return NotFound();

        var plan = await GetOwnedPlanAsync(id, trainer.Id);

        if (plan == null)
            return NotFound();

        plan.Exercises = plan.Exercises
            .OrderBy(e => e.Order)
            .ToList();

        return View(plan);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer == null)
            return NotFound();

        var plan = await _context.WorkoutPlans
            .Include(p => p.Exercises)
            .FirstOrDefaultAsync(p =>
                p.Id == id &&
                p.TrainerProfileId == trainer.Id);

        if (plan == null)
            return NotFound();

        var model = new WorkoutPlanFormViewModel
        {
            Title = plan.Title,
            Description = plan.Description,
            Goal = plan.Goal,
            DifficultyLevel = plan.DifficultyLevel,
            DurationWeeks = plan.DurationWeeks,
            ExercisesText = string.Join(
                Environment.NewLine,
                plan.Exercises
                    .OrderBy(e => e.Order)
                    .Select(e =>
                        $"{e.Name} | {e.Sets} | {e.Reps} | " +
                        $"{e.RestSeconds} | {e.Notes ?? ""}"))
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        WorkoutPlanFormViewModel model)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer == null)
            return NotFound();

        var plan = await _context.WorkoutPlans
            .Include(p => p.Exercises)
            .FirstOrDefaultAsync(p =>
                p.Id == id &&
                p.TrainerProfileId == trainer.Id);

        if (plan == null)
            return NotFound();

        if (!IsValidDifficulty(model.DifficultyLevel))
        {
            ModelState.AddModelError(
                nameof(model.DifficultyLevel),
                "Select a valid difficulty level.");
        }

        var exercises = ParseExercises(
            model.ExercisesText,
            out var exerciseError);

        if (exerciseError != null)
        {
            ModelState.AddModelError(
                nameof(model.ExercisesText),
                exerciseError);
        }

        if (!ModelState.IsValid)
            return View(model);

        plan.Title = model.Title.Trim();
        plan.Description = model.Description?.Trim();
        plan.Goal = model.Goal.Trim();
        plan.DifficultyLevel = model.DifficultyLevel;
        plan.DurationWeeks = model.DurationWeeks;
        plan.UpdatedAt = DateTime.UtcNow;

        _context.WorkoutExercises.RemoveRange(plan.Exercises);
        plan.Exercises = exercises;

        await _context.SaveChangesAsync();

        TempData["Success"] = "Workout plan updated successfully.";

        return RedirectToAction(nameof(Details), new { id = plan.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Assign(int id)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer == null)
            return NotFound();

        var plan = await _context.WorkoutPlans
            .Include(p => p.Assignments)
            .FirstOrDefaultAsync(p =>
                p.Id == id &&
                p.TrainerProfileId == trainer.Id);

        if (plan == null)
            return NotFound();

        var clients = await _context.ClientProfiles
            .AsNoTracking()
            .Where(c => c.TrainerId == trainer.Id)
            .Include(c => c.User)
            .OrderBy(c => c.User.FullName)
            .ToListAsync();

        var assignedIds = plan.Assignments
            .Select(a => a.ClientProfileId)
            .ToHashSet();

        var model = new AssignWorkoutPlanViewModel
        {
            WorkoutPlanId = plan.Id,
            PlanTitle = plan.Title,
            Clients = clients.Select(c => new ClientAssignmentOption
            {
                ClientProfileId = c.Id,
                FullName = c.User.FullName,
                Email = c.User.Email ?? "",
                IsSelected = assignedIds.Contains(c.Id)
            }).ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(
        AssignWorkoutPlanViewModel model)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer == null)
            return NotFound();

        var plan = await _context.WorkoutPlans
            .Include(p => p.Assignments)
            .FirstOrDefaultAsync(p =>
                p.Id == model.WorkoutPlanId &&
                p.TrainerProfileId == trainer.Id);

        if (plan == null)
            return NotFound();

        model.SelectedClientIds = model.SelectedClientIds
            .Distinct()
            .ToList();

        var ownedClientIds = await _context.ClientProfiles
            .Where(c => c.TrainerId == trainer.Id)
            .Select(c => c.Id)
            .ToListAsync();

        // Never trust client IDs posted by the browser.
        if (model.SelectedClientIds.Except(ownedClientIds).Any())
        {
            ModelState.AddModelError(
                "",
                "One or more selected clients do not belong to you.");

            return await BuildAssignViewAsync(
                plan,
                trainer.Id,
                model.SelectedClientIds);
        }

        var existing = plan.Assignments.ToList();

        // Remove assignments unchecked by the trainer.
        var removals = existing
            .Where(a => !model.SelectedClientIds.Contains(a.ClientProfileId))
            .ToList();

        _context.ClientWorkoutPlans.RemoveRange(removals);

        var existingIds = existing
            .Select(a => a.ClientProfileId)
            .ToHashSet();


        // Add new assignments and notify each newly assigned client.
        var now = DateTime.UtcNow;

        foreach (var clientId in model.SelectedClientIds)
        {
            if (!existingIds.Contains(clientId))
            {
                _context.ClientWorkoutPlans.Add(new ClientWorkoutPlan
                {
                    WorkoutPlanId = plan.Id,
                    ClientProfileId = clientId,
                    AssignedAt = now,
                    Status = "Active"
                });

                _context.ClientNotifications.Add(new ClientNotification
                {
                    ClientProfileId = clientId,
                    Title = "New workout plan assigned",
                    Message = $"Your trainer assigned you the workout plan '{plan.Title}'.",
                    Type = "WorkoutPlan",
                    IsRead = false,
                    CreatedAt = now
                });
            }
        }

        await _context.SaveChangesAsync();

        TempData["Success"] = "Workout plan assignments saved.";

        return RedirectToAction(nameof(Details), new { id = plan.Id });
    }

    private async Task<IActionResult> BuildAssignViewAsync(
        WorkoutPlan plan,
        int trainerId,
        List<int> selectedIds)
    {
        var clients = await _context.ClientProfiles
            .AsNoTracking()
            .Where(c => c.TrainerId == trainerId)
            .Include(c => c.User)
            .OrderBy(c => c.User.FullName)
            .ToListAsync();

        var model = new AssignWorkoutPlanViewModel
        {
            WorkoutPlanId = plan.Id,
            PlanTitle = plan.Title,
            SelectedClientIds = selectedIds,
            Clients = clients.Select(c => new ClientAssignmentOption
            {
                ClientProfileId = c.Id,
                FullName = c.User.FullName,
                Email = c.User.Email ?? "",
                IsSelected = selectedIds.Contains(c.Id)
            }).ToList()
        };

        return View("Assign", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAssignment(
        int id,
        int assignmentId)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer == null)
            return NotFound();

        var assignment = await _context.ClientWorkoutPlans
            .Include(a => a.WorkoutPlan)
            .FirstOrDefaultAsync(a =>
                a.Id == assignmentId &&
                a.WorkoutPlanId == id &&
                a.WorkoutPlan.TrainerProfileId == trainer.Id);

        if (assignment == null)
            return NotFound();

        _context.ClientWorkoutPlans.Remove(assignment);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Client assignment removed.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer == null)
            return NotFound();

        var plan = await _context.WorkoutPlans
            .FirstOrDefaultAsync(p =>
                p.Id == id &&
                p.TrainerProfileId == trainer.Id);

        if (plan == null)
            return NotFound();

        // Exercises and assignments are deleted through configured cascade rules.
        _context.WorkoutPlans.Remove(plan);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Workout plan deleted.";

        return RedirectToAction(nameof(Index));
    }

    private static bool IsValidDifficulty(string? value)
    {
        return value is "Beginner" or "Intermediate" or "Advanced";
    }

    private static List<WorkoutExercise> ParseExercises(
        string? text,
        out string? error)
    {
        error = null;

        var lines = (text ?? "")
            .Split(
                new[] { "\r\n", "\n" },
                StringSplitOptions.RemoveEmptyEntries |
                StringSplitOptions.TrimEntries);

        if (lines.Length == 0)
        {
            error = "Add at least one exercise.";
            return new List<WorkoutExercise>();
        }

        if (lines.Length > 100)
        {
            error = "A workout plan cannot contain more than 100 exercises.";
            return new List<WorkoutExercise>();
        }

        var result = new List<WorkoutExercise>();

        for (var i = 0; i < lines.Length; i++)
        {
            var parts = lines[i]
                .Split('|')
                .Select(p => p.Trim())
                .ToArray();

            if (parts.Length < 4 || parts.Length > 5)
            {
                error =
                    $"Line {i + 1}: use Name | Sets | Reps | Rest seconds | Optional notes.";
                return new List<WorkoutExercise>();
            }

            if (string.IsNullOrWhiteSpace(parts[0]) ||
                parts[0].Length > 120)
            {
                error = $"Line {i + 1}: enter an exercise name up to 120 characters.";
                return new List<WorkoutExercise>();
            }

            if (!int.TryParse(parts[1], out var sets) ||
                sets < 1 || sets > 20)
            {
                error = $"Line {i + 1}: sets must be between 1 and 20.";
                return new List<WorkoutExercise>();
            }

            if (string.IsNullOrWhiteSpace(parts[2]) ||
                parts[2].Length > 30)
            {
                error = $"Line {i + 1}: enter reps, such as 10 or 8-12.";
                return new List<WorkoutExercise>();
            }

            if (!int.TryParse(parts[3], out var rest) ||
                rest < 0 || rest > 3600)
            {
                error = $"Line {i + 1}: rest must be between 0 and 3600 seconds.";
                return new List<WorkoutExercise>();
            }

            var notes = parts.Length == 5 ? parts[4] : "";

            if (notes.Length > 300)
            {
                error = $"Line {i + 1}: notes cannot exceed 300 characters.";
                return new List<WorkoutExercise>();
            }

            result.Add(new WorkoutExercise
            {
                Name = parts[0],
                Sets = sets,
                Reps = parts[2],
                RestSeconds = rest,
                Notes = string.IsNullOrWhiteSpace(notes) ? null : notes,
                Order = i + 1
            });
        }

        return result;
    }
}