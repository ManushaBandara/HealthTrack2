
using System.Security.Claims;
using HealthTrack.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Client")]
public class NotificationsController : Controller
{
    private readonly ApplicationDbContext _context;

    public NotificationsController(ApplicationDbContext context)
    {
        _context = context;
    }

    private async Task<int?> GetCurrentClientIdAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return null;

        return await _context.ClientProfiles
            .Where(c => c.UserId == userId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync();
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var clientId = await GetCurrentClientIdAsync();

        if (clientId is null)
            return Forbid();

        var notifications = await _context.ClientNotifications
            .AsNoTracking()
            .Where(n => n.ClientProfileId == clientId.Value)
            .OrderByDescending(n => n.CreatedAt)
            .Take(50)
            .ToListAsync();

        return View(notifications);
    }

    [HttpGet]
    public async Task<IActionResult> UnreadCount()
    {
        var clientId = await GetCurrentClientIdAsync();

        if (clientId is null)
            return Forbid();

        var count = await _context.ClientNotifications
            .CountAsync(n =>
                n.ClientProfileId == clientId.Value &&
                !n.IsRead);

        return Json(new { count });
    }


    [HttpGet]
    public async Task<IActionResult> Recent()
    {
        var clientId = await GetCurrentClientIdAsync();

        if (clientId is null)
            return Forbid();

        var notifications = await _context.ClientNotifications
            .AsNoTracking()
            .Where(n => n.ClientProfileId == clientId.Value)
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
        var clientId = await GetCurrentClientIdAsync();

        if (clientId is null)
            return Forbid();

        var notification = await _context.ClientNotifications
            .FirstOrDefaultAsync(n =>
                n.Id == id &&
                n.ClientProfileId == clientId.Value);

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
        var clientId = await GetCurrentClientIdAsync();

        if (clientId is null)
            return Forbid();

        var unreadNotifications = await _context.ClientNotifications
            .Where(n =>
                n.ClientProfileId == clientId.Value &&
                !n.IsRead)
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
