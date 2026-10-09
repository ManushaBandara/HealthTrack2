using HealthTrack.Data;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Admin")]
public class TrainersController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ApplicationDbContext _context;
    private readonly ILogger<TrainersController> _logger;

    private const int PageSize = 10;

    public TrainersController(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ApplicationDbContext context,
        ILogger<TrainersController> logger)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _context = context;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search,
        string? status,
        int page = 1)
    {
        page = Math.Max(1, page);

        var trainerUsers = await _userManager.GetUsersInRoleAsync("Trainer");

        var profiles = await _context.TrainerProfiles
            .Include(t => t.Clients)
            .ToListAsync();

        var profileLookup = profiles.ToDictionary(p => p.UserId);

        var items = new List<AdminTrainerItemViewModel>();

        foreach (var user in trainerUsers)
        {
            var lockoutEnd = await _userManager.GetLockoutEndDateAsync(user);

            profileLookup.TryGetValue(user.Id, out var profile);

            items.Add(new AdminTrainerItemViewModel
            {
                UserId = user.Id,
                FullName = string.IsNullOrWhiteSpace(user.FullName)
                    ? user.Email ?? "Unnamed trainer"
                    : user.FullName,
                Email = user.Email ?? string.Empty,
                Specialization = profile?.Specialization ?? "Not specified",
                CreatedAt = user.CreatedAt,
                AssignedClients = profile?.Clients.Count ?? 0,
                IsLockedOut = lockoutEnd.HasValue &&
                              lockoutEnd.Value > DateTimeOffset.UtcNow
            });
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            items = items.Where(t =>
                t.FullName.Contains(
                    term, StringComparison.OrdinalIgnoreCase) ||
                t.Email.Contains(
                    term, StringComparison.OrdinalIgnoreCase) ||
                t.Specialization.Contains(
                    term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (string.Equals(status, "Active",
                StringComparison.OrdinalIgnoreCase))
        {
            items = items.Where(t => !t.IsLockedOut).ToList();
        }
        else if (string.Equals(status, "Locked",
                     StringComparison.OrdinalIgnoreCase))
        {
            items = items.Where(t => t.IsLockedOut).ToList();
        }

        var total = items.Count;
        var totalPages = (int)Math.Ceiling(total / (double)PageSize);

        if (totalPages > 0)
        {
            page = Math.Min(page, totalPages);
        }
        else
        {
            page = 1;
        }

        var pagedTrainers = items
            .OrderBy(t => t.FullName)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToList();

        var model = new AdminTrainersViewModel
        {
            Search = search ?? string.Empty,
            StatusFilter = status ?? string.Empty,
            CurrentPage = page,
            TotalPages = totalPages,
            TotalTrainers = total,
            Trainers = pagedTrainers
        };

        return View(model);
    }

    // GET: /Trainers/Create
    [HttpGet]
    public IActionResult Create()
    {
        return View(new TrainerCreateViewModel());
    }

    // POST: /Trainers/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TrainerCreateViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim();

        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            ModelState.AddModelError(
                nameof(model.Email),
                "An account with this email already exists.");

            return View(model);
        }

        if (!await _roleManager.RoleExistsAsync("Trainer"))
        {
            ModelState.AddModelError(
                string.Empty,
                "The Trainer role is missing. Run the application role seeder first.");

            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = model.FullName.Trim(),
            CreatedAt = DateTime.UtcNow,
            EmailConfirmed = false,
            LockoutEnabled = true
        };

        var createResult = await _userManager.CreateAsync(user, model.Password);

        if (!createResult.Succeeded)
        {
            foreach (var error in createResult.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, "Trainer");

        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);

            foreach (var error in roleResult.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        try
        {
            var profile = new TrainerProfile
            {
                UserId = user.Id,
                Specialization = model.Specialization.Trim(),
                Bio = model.Bio.Trim()
            };

            _context.TrainerProfiles.Add(profile);
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to create a profile for trainer {UserId}.",
                user.Id);

            await _userManager.DeleteAsync(user);

            ModelState.AddModelError(
                string.Empty,
                "The trainer profile could not be created. No trainer account was retained.");

            return View(model);
        }

        _logger.LogInformation(
            "Administrator {AdminId} created trainer {TrainerId}.",
            _userManager.GetUserId(User),
            user.Id);

        TempData["Success"] =
            $"Trainer {user.FullName} was created successfully.";

        return RedirectToAction(nameof(Index));
    }

    // GET: /Trainers/Edit/{id}
    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var user = await _userManager.FindByIdAsync(id);

        if (user is null ||
            !await _userManager.IsInRoleAsync(user, "Trainer"))
        {
            return NotFound();
        }

        var profile = await _context.TrainerProfiles
            .FirstOrDefaultAsync(t => t.UserId == user.Id);

        var model = new TrainerEditViewModel
        {
            UserId = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Specialization = profile?.Specialization ?? string.Empty,
            Bio = profile?.Bio ?? string.Empty
        };

        return View(model);
    }

    // POST: /Trainers/Edit
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(TrainerEditViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByIdAsync(model.UserId);

        if (user is null ||
            !await _userManager.IsInRoleAsync(user, "Trainer"))
        {
            return NotFound();
        }

        var profile = await _context.TrainerProfiles
            .FirstOrDefaultAsync(t => t.UserId == user.Id);

        user.FullName = model.FullName.Trim();

        var updateResult = await _userManager.UpdateAsync(user);

        if (!updateResult.Succeeded)
        {
            foreach (var error in updateResult.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        if (profile is null)
        {
            profile = new TrainerProfile
            {
                UserId = user.Id,
                Specialization = model.Specialization.Trim(),
                Bio = model.Bio.Trim()
            };

            _context.TrainerProfiles.Add(profile);
        }
        else
        {
            profile.Specialization = model.Specialization.Trim();
            profile.Bio = model.Bio.Trim();
        }

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Administrator {AdminId} updated trainer {TrainerId}.",
            _userManager.GetUserId(User),
            user.Id);

        TempData["Success"] = "Trainer details updated successfully.";

        return RedirectToAction(nameof(Index));
    }

    // POST: /Trainers/ToggleLock
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLock(
        string userId,
        string? search,
        string? status,
        int page = 1)
    {
        var user = await _userManager.FindByIdAsync(userId);

        if (user is null ||
            !await _userManager.IsInRoleAsync(user, "Trainer"))
        {
            TempData["Error"] = "Trainer not found.";
            return RedirectToIndex(search, status, page);
        }

        var lockoutEnd = await _userManager.GetLockoutEndDateAsync(user);

        if (lockoutEnd.HasValue &&
            lockoutEnd.Value > DateTimeOffset.UtcNow)
        {
            var unlockResult = await _userManager.SetLockoutEndDateAsync(
                user, DateTimeOffset.UtcNow);

            if (!unlockResult.Succeeded)
            {
                TempData["Error"] = "Could not unlock this trainer account.";
                return RedirectToIndex(search, status, page);
            }

            TempData["Success"] = $"Unlocked {user.Email}.";
        }
        else
        {
            var enableResult =
                await _userManager.SetLockoutEnabledAsync(user, true);

            if (!enableResult.Succeeded)
            {
                TempData["Error"] = "Could not enable account lockout.";
                return RedirectToIndex(search, status, page);
            }

            var lockResult = await _userManager.SetLockoutEndDateAsync(
                user, DateTimeOffset.MaxValue);

            if (!lockResult.Succeeded)
            {
                TempData["Error"] = "Could not lock this trainer account.";
                return RedirectToIndex(search, status, page);
            }

            TempData["Success"] = $"Locked {user.Email}.";
        }

        _logger.LogWarning(
            "Administrator {AdminId} changed lockout state for trainer {TrainerId}.",
            _userManager.GetUserId(User),
            user.Id);

        return RedirectToIndex(search, status, page);
    }

    // POST: /Trainers/Delete
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(
        string userId,
        string? search,
        string? status,
        int page = 1)
    {
        var user = await _userManager.FindByIdAsync(userId);

        if (user is null ||
            !await _userManager.IsInRoleAsync(user, "Trainer"))
        {
            TempData["Error"] = "Trainer not found.";
            return RedirectToIndex(search, status, page);
        }

        var profile = await _context.TrainerProfiles
            .Include(t => t.Clients)
            .FirstOrDefaultAsync(t => t.UserId == user.Id);

        if (profile?.Clients.Count > 0)
        {
            TempData["Error"] =
                "This trainer still has assigned clients. Reassign those clients before deleting the trainer.";

            return RedirectToIndex(search, status, page);
        }

        var result = await _userManager.DeleteAsync(user);

        if (!result.Succeeded)
        {
            TempData["Error"] = string.Join(
                " ", result.Errors.Select(e => e.Description));

            return RedirectToIndex(search, status, page);
        }

        _logger.LogWarning(
            "Administrator {AdminId} deleted trainer {TrainerId}.",
            _userManager.GetUserId(User),
            user.Id);

        TempData["Success"] = "Trainer account deleted successfully.";

        return RedirectToIndex(search, status, page);
    }

    private IActionResult RedirectToIndex(
        string? search,
        string? status,
        int page)
    {
        return RedirectToAction(nameof(Index), new
        {
            search,
            status,
            page = Math.Max(1, page)
        });
    }
}