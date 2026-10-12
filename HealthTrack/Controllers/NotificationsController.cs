
using System.Security.Claims;
using HealthTrack.Data;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Client,Trainer,Admin")]
public class NotificationsController : Controller
{
    private readonly ApplicationDbContext _context;

    public NotificationsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // Returns notifications belonging only to the logged-in user.
    private async Task<IQueryable<ClientNotification>?> GetCurrentUserNotificationsAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return null;

        // Client notifications use the existing ClientProfileId.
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

        // Trainer and Admin notifications use RecipientUserId.
        if (User.IsInRole("Trainer") || User.IsInRole("Admin"))
        {
            return _context.ClientNotifications
                .Where(n => n.RecipientUserId == userId);
        }

        return null;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var query = await GetCurrentUserNotificationsAsync();

        if (query is null)
            return Forbid();

        var notifications = await query
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAt)
            .Take(50)
            .ToListAsync();

        return View(notifications);
    }

    [HttpGet]
    public async Task<IActionResult> UnreadCount()
    {
        var query = await GetCurrentUserNotificationsAsync();

        if (query is null)
            return Forbid();

        var count = await query
            .CountAsync(n => !n.IsRead);

        return Json(new { count });
    }

    [HttpGet]
    public async Task<IActionResult> Recent()
    {
        var query = await GetCurrentUserNotificationsAsync();

        if (query is null)
            return Forbid();

        var notifications = await query
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAt)
            .Take(5)
            .Select(n => new
            {
                n.Id,
                n.Title,
                n.Message,
                n.Type,
                n.IsRead,
                n.CreatedAt
            })
            .ToListAsync();

        return Json(notifications);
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

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }
}
