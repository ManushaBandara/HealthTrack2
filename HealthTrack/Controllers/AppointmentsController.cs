
using HealthTrack.Data;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Admin")]
public class AppointmentsController : Controller
{
    private readonly ApplicationDbContext _db;

    private static readonly string[] ValidStatuses =
    [
        "Pending",
        "Approved",
        "Rejected",
        "Cancelled",
        "Completed",
        "NoShow"
    ];

    public AppointmentsController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search,
        string? status,
        DateTime? dateFrom,
        DateTime? dateTo)
    {
        var query = _db.Appointments
            .AsNoTracking()
            .Include(a => a.Client)
                .ThenInclude(c => c.User)
            .Include(a => a.Trainer)
                .ThenInclude(t => t.User)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(a =>
                a.Client.User.FullName.Contains(term) ||
                a.Client.User.Email!.Contains(term) ||
                a.Trainer.User.FullName.Contains(term) ||
                a.Trainer.User.Email!.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(status) &&
            ValidStatuses.Contains(status))
        {
            query = query.Where(a => a.Status == status);
        }

        if (dateFrom.HasValue)
        {
            query = query.Where(a =>
                a.StartTime >= dateFrom.Value.Date);
        }

        if (dateTo.HasValue)
        {
            var exclusiveEnd = dateTo.Value.Date.AddDays(1);

            query = query.Where(a =>
                a.StartTime < exclusiveEnd);
        }

        var now = DateTime.UtcNow;

        var model = new AdminAppointmentsViewModel
        {
            Search = search ?? "",
            StatusFilter = status ?? "",
            DateFrom = dateFrom,
            DateTo = dateTo,

            TotalAppointments = await _db.Appointments.CountAsync(),

            PendingAppointments = await _db.Appointments
                .CountAsync(a => a.Status == "Pending"),

            UpcomingAppointments = await _db.Appointments
                .CountAsync(a =>
                    a.Status == "Approved" &&
                    a.StartTime >= now),

            CompletedAppointments = await _db.Appointments
                .CountAsync(a => a.Status == "Completed"),

            Appointments = await query
                .OrderByDescending(a => a.StartTime)
                .Take(200)
                .ToListAsync(),

            TrainerOptions = await _db.TrainerProfiles
                .AsNoTracking()
                .Where(t => t.User.LockoutEnd == null ||
                            t.User.LockoutEnd <= DateTimeOffset.UtcNow)
                .OrderBy(t => t.User.FullName)
                .Select(t => new SelectListItem
                {
                    Value = t.Id.ToString(),
                    Text = t.User.FullName
                })
                .ToListAsync()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(
        int id,
        string status,
        string? search,
        string? statusFilter,
        DateTime? dateFrom,
        DateTime? dateTo)
    {
        if (!ValidStatuses.Contains(status))
            return BadRequest();

        var appointment = await _db.Appointments.FindAsync(id);

        if (appointment == null)
            return NotFound();

        // Only allow sensible status transitions.
        var allowed = appointment.Status switch
        {
            "Pending" => status is "Approved" or "Rejected" or "Cancelled",
            "Approved" => status is "Cancelled" or "Completed" or "NoShow",
            _ => false
        };

        if (!allowed)
        {
            TempData["Error"] =
                $"Cannot change an appointment from {appointment.Status} to {status}.";
            return RedirectToIndex(search, statusFilter, dateFrom, dateTo);
        }

        appointment.Status = status;
        appointment.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        TempData["Success"] = $"Appointment marked as {status}.";
        return RedirectToIndex(search, statusFilter, dateFrom, dateTo);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reschedule(
        int id,
        DateTime startTime,
        int durationMinutes,
        string? search,
        string? statusFilter,
        DateTime? dateFrom,
        DateTime? dateTo)
    {
        if (startTime <= DateTime.Now)
        {
            TempData["Error"] = "Choose a future appointment time.";
            return RedirectToIndex(search, statusFilter, dateFrom, dateTo);
        }

        if (durationMinutes is < 15 or > 180)
        {
            TempData["Error"] = "Duration must be between 15 and 180 minutes.";
            return RedirectToIndex(search, statusFilter, dateFrom, dateTo);
        }

        var appointment = await _db.Appointments
            .Include(a => a.Trainer)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment == null)
            return NotFound();

        if (appointment.Status is not ("Pending" or "Approved"))
        {
            TempData["Error"] =
                "Only pending or approved appointments can be rescheduled.";
            return RedirectToIndex(search, statusFilter, dateFrom, dateTo);
        }

        var endTime = startTime.AddMinutes(durationMinutes);

        var hasConflict = await _db.Appointments.AnyAsync(a =>
            a.Id != id &&
            a.TrainerProfileId == appointment.TrainerProfileId &&
            a.Status == "Approved" &&
            a.StartTime < endTime &&
            a.StartTime.AddMinutes(a.DurationMinutes) > startTime);

        if (hasConflict)
        {
            TempData["Error"] =
                "The trainer already has an approved appointment during that time.";
            return RedirectToIndex(search, statusFilter, dateFrom, dateTo);
        }

        appointment.StartTime = startTime;
        appointment.DurationMinutes = durationMinutes;
        appointment.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        TempData["Success"] = "Appointment rescheduled.";
        return RedirectToIndex(search, statusFilter, dateFrom, dateTo);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReassignTrainer(
        int id,
        int trainerProfileId,
        string? search,
        string? statusFilter,
        DateTime? dateFrom,
        DateTime? dateTo)
    {
        var appointment = await _db.Appointments
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment == null)
            return NotFound();

        if (appointment.Status is not ("Pending" or "Approved"))
        {
            TempData["Error"] =
                "The trainer can only be changed for pending or approved appointments.";
            return RedirectToIndex(search, statusFilter, dateFrom, dateTo);
        }

        var trainer = await _db.TrainerProfiles
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.Id == trainerProfileId);

        if (trainer == null ||
            (trainer.User.LockoutEnd.HasValue &&
             trainer.User.LockoutEnd > DateTimeOffset.UtcNow))
        {
            TempData["Error"] = "Select a valid, active trainer.";
            return RedirectToIndex(search, statusFilter, dateFrom, dateTo);
        }

        var endTime = appointment.StartTime
            .AddMinutes(appointment.DurationMinutes);

        var hasConflict = await _db.Appointments.AnyAsync(a =>
            a.Id != id &&
            a.TrainerProfileId == trainerProfileId &&
            a.Status == "Approved" &&
            a.StartTime < endTime &&
            a.StartTime.AddMinutes(a.DurationMinutes) > appointment.StartTime);

        if (hasConflict)
        {
            TempData["Error"] =
                "That trainer already has an approved appointment at this time.";
            return RedirectToIndex(search, statusFilter, dateFrom, dateTo);
        }

        appointment.TrainerProfileId = trainerProfileId;
        appointment.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        TempData["Success"] = "Trainer reassigned.";
        return RedirectToIndex(search, statusFilter, dateFrom, dateTo);
    }

    private RedirectToActionResult RedirectToIndex(
        string? search,
        string? status,
        DateTime? dateFrom,
        DateTime? dateTo)
    {
        return RedirectToAction(nameof(Index), new
        {
            search,
            status,
            dateFrom = dateFrom?.ToString("yyyy-MM-dd"),
            dateTo = dateTo?.ToString("yyyy-MM-dd")
        })!;
    }
}