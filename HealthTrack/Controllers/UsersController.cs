
using HealthTrack.Data;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Admin")]
public class UsersController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ApplicationDbContext _context;
    private readonly ILogger<UsersController> _logger;

    private const int PageSize = 10;

    private static readonly string[] AllowedRoles =
    [
        "Admin",
        "Trainer",
        "Client"
    ];

    public UsersController(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ApplicationDbContext context,
        ILogger<UsersController> logger)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _context = context;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search,
        string? role,
        string? status,
        int page = 1)
    {
        page = Math.Max(1, page);

        var users = await _userManager.Users
            .OrderByDescending(u => u.CreatedAt)
            .ToListAsync();

        var items = new List<AdminUserItemViewModel>();

        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);

            var lockoutEnd = await _userManager.GetLockoutEndDateAsync(user);

            items.Add(new AdminUserItemViewModel
            {
                Id = user.Id,
                FullName = string.IsNullOrWhiteSpace(user.FullName)
                    ? user.Email ?? "Unnamed user"
                    : user.FullName,
                Email = user.Email ?? string.Empty,
                Role = roles.FirstOrDefault() ?? "No role",
                CreatedAt = user.CreatedAt,
                IsLockedOut = lockoutEnd.HasValue &&
                              lockoutEnd.Value > DateTimeOffset.UtcNow,
                EmailConfirmed = user.EmailConfirmed
            });
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            items = items.Where(u =>
                    u.FullName.Contains(
                        term, StringComparison.OrdinalIgnoreCase) ||
                    u.Email.Contains(
                        term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            items = items.Where(u =>
                    string.Equals(
                        u.Role, role, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase))
        {
            items = items.Where(u => !u.IsLockedOut).ToList();
        }
        else if (string.Equals(
                     status, "Locked", StringComparison.OrdinalIgnoreCase))
        {
            items = items.Where(u => u.IsLockedOut).ToList();
        }

        var totalUsers = items.Count;
        var totalPages = (int)Math.Ceiling(totalUsers / (double)PageSize);

        if (totalPages > 0 && page > totalPages)
        {
            page = totalPages;
        }

        var pagedUsers = items
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToList();

        var model = new AdminUsersViewModel
        {
            Search = search ?? string.Empty,
            RoleFilter = role ?? string.Empty,
            StatusFilter = status ?? string.Empty,
            CurrentPage = page,
            TotalPages = totalPages,
            TotalUsers = totalUsers,
            Users = pagedUsers
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(
        string userId,
        string newRole,
        string? search,
        string? role,
        string? status,
        int page = 1)
    {
        if (!AllowedRoles.Contains(newRole, StringComparer.Ordinal))
        {
            TempData["Error"] = "The selected role is invalid.";
            return RedirectToIndex(search, role, status, page);
        }

        if (!await _roleManager.RoleExistsAsync(newRole))
        {
            TempData["Error"] = "That role does not exist.";
            return RedirectToIndex(search, role, status, page);
        }

        var currentAdminId = _userManager.GetUserId(User);

        if (userId == currentAdminId)
        {
            TempData["Error"] = "You cannot change your own role.";
            return RedirectToIndex(search, role, status, page);
        }

        var target = await _userManager.FindByIdAsync(userId);

        if (target == null)
        {
            TempData["Error"] = "User not found.";
            return RedirectToIndex(search, role, status, page);
        }

        var oldRoles = await _userManager.GetRolesAsync(target);

        if (oldRoles.Contains("Admin") &&
            !string.Equals(newRole, "Admin", StringComparison.Ordinal))
        {
            var admins = await _userManager.GetUsersInRoleAsync("Admin");

            if (admins.Count <= 1)
            {
                TempData["Error"] =
                    "The last administrator cannot be demoted.";
                return RedirectToIndex(search, role, status, page);
            }
        }

        var removeResult = await _userManager.RemoveFromRolesAsync(
            target, oldRoles);

        if (!removeResult.Succeeded)
        {
            TempData["Error"] = "Could not update the user's existing roles.";
            return RedirectToIndex(search, role, status, page);
        }

        var addResult = await _userManager.AddToRoleAsync(target, newRole);

        if (!addResult.Succeeded)
        {
            // Attempt to restore the previous roles if the new role fails.
            if (oldRoles.Count > 0)
            {
                await _userManager.AddToRolesAsync(target, oldRoles);
            }

            TempData["Error"] = "Could not assign the selected role.";
            return RedirectToIndex(search, role, status, page);
        }

        _logger.LogInformation(
            "Administrator {AdminId} changed role for user {UserId} to {Role}.",
            currentAdminId, target.Id, newRole);

        TempData["Success"] =
            $"Role updated for {target.Email}.";

        return RedirectToIndex(search, role, status, page);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLock(
        string userId,
        string? search,
        string? role,
        string? status,
        int page = 1)
    {
        var currentAdminId = _userManager.GetUserId(User);

        if (userId == currentAdminId)
        {
            TempData["Error"] = "You cannot lock your own account.";
            return RedirectToIndex(search, role, status, page);
        }

        var target = await _userManager.FindByIdAsync(userId);

        if (target == null)
        {
            TempData["Error"] = "User not found.";
            return RedirectToIndex(search, role, status, page);
        }

        var lockoutEnd = await _userManager.GetLockoutEndDateAsync(target);

        if (lockoutEnd.HasValue &&
            lockoutEnd.Value > DateTimeOffset.UtcNow)
        {
            var unlockResult = await _userManager.SetLockoutEndDateAsync(
                target, DateTimeOffset.UtcNow);

            if (!unlockResult.Succeeded)
            {
                TempData["Error"] = "Could not unlock this account.";
                return RedirectToIndex(search, role, status, page);
            }

            TempData["Success"] = $"Account unlocked: {target.Email}.";
        }
        else
        {
            var enableResult =
                await _userManager.SetLockoutEnabledAsync(target, true);

            if (!enableResult.Succeeded)
            {
                TempData["Error"] = "Could not enable account locking.";
                return RedirectToIndex(search, role, status, page);
            }

            var lockResult = await _userManager.SetLockoutEndDateAsync(
                target, DateTimeOffset.MaxValue);

            if (!lockResult.Succeeded)
            {
                TempData["Error"] = "Could not lock this account.";
                return RedirectToIndex(search, role, status, page);
            }

            TempData["Success"] = $"Account locked: {target.Email}.";
        }

        _logger.LogWarning(
            "Administrator {AdminId} changed lockout state for user {UserId}.",
            currentAdminId, target.Id);

        return RedirectToIndex(search, role, status, page);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(
        string userId,
        string? search,
        string? role,
        string? status,
        int page = 1)
    {
        var currentAdminId = _userManager.GetUserId(User);

        if (userId == currentAdminId)
        {
            TempData["Error"] = "You cannot delete your own account.";
            return RedirectToIndex(search, role, status, page);
        }

        var target = await _userManager.FindByIdAsync(userId);

        if (target == null)
        {
            TempData["Error"] = "User not found.";
            return RedirectToIndex(search, role, status, page);
        }

        var targetRoles = await _userManager.GetRolesAsync(target);

        if (targetRoles.Contains("Admin"))
        {
            var admins = await _userManager.GetUsersInRoleAsync("Admin");

            if (admins.Count <= 1)
            {
                TempData["Error"] =
                    "You cannot delete the last administrator.";
                return RedirectToIndex(search, role, status, page);
            }
        }

        // Avoid SQL Server FK errors when clients are assigned to this trainer.
        var trainer = await _context.TrainerProfiles
            .Include(t => t.Clients)
            .FirstOrDefaultAsync(t => t.UserId == target.Id);

        if (trainer?.Clients.Count > 0)
        {
            TempData["Error"] =
                "Reassign this trainer's clients before deleting the account.";
            return RedirectToIndex(search, role, status, page);
        }

        var result = await _userManager.DeleteAsync(target);

        if (!result.Succeeded)
        {
            TempData["Error"] =
                string.Join(" ", result.Errors.Select(e => e.Description));

            return RedirectToIndex(search, role, status, page);
        }

        _logger.LogWarning(
            "Administrator {AdminId} deleted user {UserId}.",
            currentAdminId, userId);

        TempData["Success"] = "User account deleted successfully.";

        return RedirectToIndex(search, role, status, page);
    }

    private IActionResult RedirectToIndex(
        string? search,
        string? role,
        string? status,
        int page)
    {
        return RedirectToAction(nameof(Index), new
        {
            search,
            role,
            status,
            page = Math.Max(1, page)
        });
    }
}
