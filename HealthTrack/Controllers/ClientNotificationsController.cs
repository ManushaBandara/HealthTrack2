using System.Security.Claims;
using HealthTrack.Data;
using HealthTrack.Models;
using HealthTrack.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Client,Trainer,Admin")]
public class ClientNotificationsController : Controller
{
    private readonly ApplicationDbContext _context;

    public ClientNotificationsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // Return only notifications belonging to the logged-in user.
    private async Task<IQueryable<ClientNotification>?>
        GetCurrentUserNotificationsAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
            return null;

        if (User.IsInRole("Client"))
        {
            var clientId = await _context.ClientProfiles
                .Where(c => c.UserId == userId)
                .Select(c => (int?)c.Id)
                .FirstOrDefaultAsync();

            if (clientId is null)
                return null;

            return _context.ClientNotifications
                .Where(n => n.ClientProfileId == clientId.Value);
        }

        if (User.IsInRole("Trainer") || User.IsInRole("Admin"))
        {
            return _context.ClientNotifications
                .Where(n => n.RecipientUserId == userId);
        }

        return null;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string filter = "all")
    {
        var query = await GetCurrentUserNotificationsAsync();

        if (query is null)
            return Forbid();

        filter = filter.ToLowerInvariant();

        if (filter is not ("all" or "unread" or "read"))
            filter = "all";

        var totalCount = await query.CountAsync();
        var unreadCount = await query.CountAsync(n => !n.IsRead);
        var readCount = totalCount - unreadCount;

        var filteredQuery = filter switch
        {
            "unread" => query.Where(n => !n.IsRead),
            "read" => query.Where(n => n.IsRead),
            _ => query
        };

        var notifications = await filteredQuery
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync();

        var model = new ClientNotificationsViewModel
        {
            Notifications = notifications,
            Filter = filter,
            TotalCount = totalCount,
            UnreadCount = unreadCount,
            ReadCount = readCount
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAsRead(int id)
    {
        var query = await GetCurrentUserNotificationsAsync();

        if (query is null)
            return Forbid();

        var notification = await query
            .FirstOrDefaultAsync(n => n.Id == id);

        if (notification is null)
            return NotFound();

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllAsRead()
    {
        var query = await GetCurrentUserNotificationsAsync();

        if (query is null)
            return Forbid();

        var unreadNotifications = await query
            .Where(n => !n.IsRead)
            .ToListAsync();

        var readAt = DateTime.UtcNow;

        foreach (var notification in unreadNotifications)
        {
            notification.IsRead = true;
            notification.ReadAt = readAt;
        }

        if (unreadNotifications.Count > 0)
            await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "All notifications have been marked as read.";

        return RedirectToAction(nameof(Index));
    }
}