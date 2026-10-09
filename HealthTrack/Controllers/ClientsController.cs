using HealthTrack.Data;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Admin")]
public class ClientsController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _context;
    private readonly ILogger<ClientsController> _logger;

    private const int PageSize = 10;

    public ClientsController(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext context,
        ILogger<ClientsController> logger)
    {
        _userManager = userManager;
        _context = context;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search,
        string? status,
        string? request,
        int page = 1)
    {
        page = Math.Max(1, page);

        var clientUsers = await _userManager.GetUsersInRoleAsync("Client");
        var clientUserIds = clientUsers.Select(u => u.Id).ToHashSet();

        var profiles = await _context.ClientProfiles
            .Include(c => c.User)
            .Include(c => c.Trainer)
                .ThenInclude(t => t.User)
            .ToListAsync();

        var trainerProfiles = await _context.TrainerProfiles
            .Include(t => t.User)
            .OrderBy(t => t.User.FullName)
            .ToListAsync();

        var trainerOptions = trainerProfiles
            .Select(t => new SelectListItem
            {
                Value = t.Id.ToString(),
                Text = string.IsNullOrWhiteSpace(t.User.FullName)
                    ? t.User.Email ?? "Unnamed trainer"
                    : t.User.FullName
            })
            .ToList();

        var trainerByUserId = trainerProfiles.ToDictionary(t => t.UserId);

        var items = new List<AdminClientItemViewModel>();

        foreach (var profile in profiles)
        {
            if (!clientUserIds.Contains(profile.UserId))
            {
                continue;
            }

            var user = profile.User;
            var lockoutEnd = await _userManager.GetLockoutEndDateAsync(user);

            trainerByUserId.TryGetValue(
                profile.RequestedTrainerUserId ?? string.Empty,
                out var requestedTrainer);

            items.Add(new AdminClientItemViewModel
            {
                ProfileId = profile.Id,
                UserId = user.Id,
                FullName = string.IsNullOrWhiteSpace(user.FullName)
                    ? user.Email ?? "Unnamed client"
                    : user.FullName,
                Email = user.Email ?? string.Empty,

                AssignedTrainerProfileId = profile.TrainerId?.ToString() ?? string.Empty,
                AssignedTrainerName = profile.Trainer is null
                    ? "Unassigned"
                    : string.IsNullOrWhiteSpace(profile.Trainer.User.FullName)
                        ? profile.Trainer.User.Email ?? "Unnamed trainer"
                        : profile.Trainer.User.FullName,

                RequestedTrainerUserId = profile.RequestedTrainerUserId ?? string.Empty,
                RequestedTrainerName = requestedTrainer is null
                    ? string.Empty
                    : string.IsNullOrWhiteSpace(requestedTrainer.User.FullName)
                        ? requestedTrainer.User.Email ?? "Unnamed trainer"
                        : requestedTrainer.User.FullName,

                TrainerRequestStatus = profile.TrainerRequestStatus,
                CreatedAt = user.CreatedAt,
                IsLockedOut = lockoutEnd.HasValue &&
                              lockoutEnd.Value > DateTimeOffset.UtcNow
            });
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            items = items.Where(c =>
                c.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.Email.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.AssignedTrainerName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.RequestedTrainerName.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase))
        {
            items = items.Where(c => !c.IsLockedOut).ToList();
        }
        else if (string.Equals(status, "Locked", StringComparison.OrdinalIgnoreCase))
        {
            items = items.Where(c => c.IsLockedOut).ToList();
        }

        if (string.Equals(request, "Pending", StringComparison.OrdinalIgnoreCase))
        {
            items = items.Where(c =>
                c.TrainerRequestStatus == "Pending").ToList();
        }
        else if (string.Equals(request, "Approved", StringComparison.OrdinalIgnoreCase))
        {
            items = items.Where(c =>
                c.TrainerRequestStatus == "Approved").ToList();
        }
        else if (string.Equals(request, "Rejected", StringComparison.OrdinalIgnoreCase))
        {
            items = items.Where(c =>
                c.TrainerRequestStatus == "Rejected").ToList();
        }
        else if (string.Equals(request, "None", StringComparison.OrdinalIgnoreCase))
        {
            items = items.Where(c =>
                c.TrainerRequestStatus == "None").ToList();
        }

        var totalClients = items.Count;
        var pendingRequests = items.Count(c =>
            c.TrainerRequestStatus == "Pending");

        var totalPages = (int)Math.Ceiling(totalClients / (double)PageSize);

        page = totalPages == 0 ? 1 : Math.Min(page, totalPages);

        var pagedClients = items
            .OrderBy(c => c.FullName)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToList();

        var model = new AdminClientsViewModel
        {
            Search = search ?? string.Empty,
            StatusFilter = status ?? string.Empty,
            RequestFilter = request ?? string.Empty,
            CurrentPage = page,
            TotalPages = totalPages,
            TotalClients = totalClients,
            PendingRequests = pendingRequests,
            TrainerOptions = trainerOptions,
            Clients = pagedClients
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignTrainer(
        string userId,
        int trainerProfileId,
        string? search,
        string? status,
        string? request,
        int page = 1)
    {
        var client = await FindClientProfileAsync(userId);

        if (client is null)
        {
            TempData["Error"] = "Client not found.";
            return RedirectToIndex(search, status, request, page);
        }

        var trainer = await _context.TrainerProfiles
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.Id == trainerProfileId);

        if (trainer is null ||
            !await _userManager.IsInRoleAsync(trainer.User, "Trainer"))
        {
            TempData["Error"] = "Select a valid trainer.";
            return RedirectToIndex(search, status, request, page);
        }

        var trainerLockout = await _userManager.GetLockoutEndDateAsync(trainer.User);

        if (trainerLockout.HasValue &&
            trainerLockout.Value > DateTimeOffset.UtcNow)
        {
            TempData["Error"] = "You cannot assign a locked trainer.";
            return RedirectToIndex(search, status, request, page);
        }

        client.TrainerId = trainer.Id;

        // A manual assignment supersedes any previous request.
        client.RequestedTrainerUserId = null;
        client.TrainerRequestStatus = "None";

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Administrator {AdminId} assigned trainer {TrainerId} to client {ClientId}.",
            _userManager.GetUserId(User),
            trainer.UserId,
            client.UserId);

        TempData["Success"] =
            $"Trainer assigned to {client.User.FullName} successfully.";

        return RedirectToIndex(search, status, request, page);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveTrainerRequest(
        string userId,
        string? search,
        string? status,
        string? request,
        int page = 1)
    {
        var client = await FindClientProfileAsync(userId);

        if (client is null)
        {
            TempData["Error"] = "Client not found.";
            return RedirectToIndex(search, status, request, page);
        }

        if (client.TrainerRequestStatus != "Pending" ||
            string.IsNullOrWhiteSpace(client.RequestedTrainerUserId))
        {
            TempData["Error"] = "This client has no pending trainer request.";
            return RedirectToIndex(search, status, request, page);
        }

        var requestedTrainer = await _context.TrainerProfiles
            .Include(t => t.User)
            .FirstOrDefaultAsync(t =>
                t.UserId == client.RequestedTrainerUserId);

        if (requestedTrainer is null ||
            !await _userManager.IsInRoleAsync(requestedTrainer.User, "Trainer"))
        {
            TempData["Error"] =
                "The requested trainer no longer exists or is not a trainer.";
            return RedirectToIndex(search, status, request, page);
        }

        var lockoutEnd = await _userManager.GetLockoutEndDateAsync(
            requestedTrainer.User);

        if (lockoutEnd.HasValue &&
            lockoutEnd.Value > DateTimeOffset.UtcNow)
        {
            TempData["Error"] =
                "The requested trainer is locked. Assign another trainer or unlock this trainer first.";
            return RedirectToIndex(search, status, request, page);
        }

        client.TrainerId = requestedTrainer.Id;
        client.TrainerRequestStatus = "Approved";
        // Keep RequestedTrainerUserId as a record of the approved request.

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Administrator {AdminId} approved trainer request for client {ClientId} and trainer {TrainerId}.",
            _userManager.GetUserId(User),
            client.UserId,
            requestedTrainer.UserId);

        TempData["Success"] =
            $"Trainer request approved for {client.User.FullName}.";

        return RedirectToIndex(search, status, request, page);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectTrainerRequest(
        string userId,
        string? search,
        string? status,
        string? request,
        int page = 1)
    {
        var client = await FindClientProfileAsync(userId);

        if (client is null)
        {
            TempData["Error"] = "Client not found.";
            return RedirectToIndex(search, status, request, page);
        }

        if (client.TrainerRequestStatus != "Pending")
        {
            TempData["Error"] = "This client has no pending trainer request.";
            return RedirectToIndex(search, status, request, page);
        }

        client.TrainerRequestStatus = "Rejected";

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Administrator {AdminId} rejected trainer request for client {ClientId}.",
            _userManager.GetUserId(User),
            client.UserId);

        TempData["Success"] =
            $"Trainer request rejected for {client.User.FullName}.";

        return RedirectToIndex(search, status, request, page);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLock(
        string userId,
        string? search,
        string? status,
        string? request,
        int page = 1)
    {
        var user = await _userManager.FindByIdAsync(userId);

        if (user is null ||
            !await _userManager.IsInRoleAsync(user, "Client"))
        {
            TempData["Error"] = "Client not found.";
            return RedirectToIndex(search, status, request, page);
        }

        if (user.Id == _userManager.GetUserId(User))
        {
            TempData["Error"] = "You cannot lock your own account.";
            return RedirectToIndex(search, status, request, page);
        }

        var lockoutEnd = await _userManager.GetLockoutEndDateAsync(user);

        if (lockoutEnd.HasValue &&
            lockoutEnd.Value > DateTimeOffset.UtcNow)
        {
            var result = await _userManager.SetLockoutEndDateAsync(
                user, DateTimeOffset.UtcNow);

            if (!result.Succeeded)
            {
                TempData["Error"] = "Could not unlock this client account.";
                return RedirectToIndex(search, status, request, page);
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
                return RedirectToIndex(search, status, request, page);
            }

            var lockResult = await _userManager.SetLockoutEndDateAsync(
                user, DateTimeOffset.MaxValue);

            if (!lockResult.Succeeded)
            {
                TempData["Error"] = "Could not lock this client account.";
                return RedirectToIndex(search, status, request, page);
            }

            TempData["Success"] = $"Locked {user.Email}.";
        }

        _logger.LogWarning(
            "Administrator {AdminId} changed lockout state for client {ClientId}.",
            _userManager.GetUserId(User),
            user.Id);

        return RedirectToIndex(search, status, request, page);
    }

    private async Task<ClientProfile?> FindClientProfileAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);

        if (user is null ||
            !await _userManager.IsInRoleAsync(user, "Client"))
        {
            return null;
        }

        return await _context.ClientProfiles
            .Include(c => c.User)
            .FirstOrDefaultAsync(c => c.UserId == userId);
    }

    private IActionResult RedirectToIndex(
        string? search,
        string? status,
        string? request,
        int page)
    {
        return RedirectToAction(nameof(Index), new
        {
            search,
            status,
            request,
            page = Math.Max(1, page)
        });
    }
}