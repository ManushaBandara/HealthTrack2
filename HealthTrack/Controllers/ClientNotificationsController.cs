
using System.Security.Claims;
using HealthTrack.Data;
using HealthTrack.Models;
using HealthTrack.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Client")]
public class ClientNotificationsController : Controller
{
    private readonly ApplicationDbContext _context;

    public ClientNotificationsController(ApplicationDbContext context)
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

    public async Task<IActionResult> Index(string filter = "all")
    {
        var client = await GetCurrentClientAsync();

        if (client == null)
            return NotFound("Client profile was not found.");

        filter = filter.ToLowerInvariant();

        if (filter is not ("all" or "unread" or "read"))
            filter = "all";

        var clientNotifications = _context.ClientNotifications
            .AsNoTracking()
            .Where(n => n.ClientProfileId == client.Id);

        var totalCount = await clientNotifications.CountAsync();
        var unreadCount = await clientNotifications.CountAsync(n => !n.IsRead);
        var readCount = totalCount - unreadCount;

        var filteredQuery = filter switch
        {
            "unread" => clientNotifications.Where(n => !n.IsRead),
            "read" => clientNotifications.Where(n => n.IsRead),
            _ => clientNotifications
        };

        var notifications = await filteredQuery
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
        var client = await GetCurrentClientAsync();

        if (client == null)
            return NotFound("Client profile was not found.");

        var notification = await _context.ClientNotifications
            .FirstOrDefaultAsync(n =>
                n.Id == id &&
                n.ClientProfileId == client.Id);

        if (notification == null)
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
        var client = await GetCurrentClientAsync();

        if (client == null)
            return NotFound("Client profile was not found.");

        var unreadNotifications = await _context.ClientNotifications
            .Where(n =>
                n.ClientProfileId == client.Id &&
                !n.IsRead)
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