
using System.Security.Claims;
using HealthTrack.Data;
using HealthTrack.Models;
using HealthTrack.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Trainer")]
public class TrainerAppointmentsController : Controller
{
    private readonly ApplicationDbContext _context;

    public TrainerAppointmentsController(ApplicationDbContext context)
    {
        _context = context;
    }

    private async Task<TrainerProfile?> GetCurrentTrainerAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return null;

        return await _context.TrainerProfiles
            .FirstOrDefaultAsync(t => t.UserId == userId);
    }

    private void AddClientNotification(
    int clientProfileId,
    string title,
    string message)
    {
        _context.ClientNotifications.Add(new ClientNotification
        {
            ClientProfileId = clientProfileId,
            Title = title,
            Message = message,
            Type = "Appointment",
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });
    }

    private IQueryable<Appointment> TrainerAppointments(int trainerId)
    {
        return _context.Appointments
            .Where(a => a.TrainerProfileId == trainerId);
    }

    private static bool CanTransition(string current, string next)
    {
        return current switch
        {
            "Pending" => next is "Approved" or "Rejected" or "Cancelled",
            "Approved" => next is "Cancelled" or "Completed" or "NoShow",
            _ => false
        };
    }

    private async Task<bool> HasConflictAsync(
        int trainerId,
        DateTime startTime,
        int durationMinutes,
        int? excludeAppointmentId = null)
    {
        var endTime = startTime.AddMinutes(durationMinutes);

        return await _context.Appointments.AnyAsync(a =>
            a.TrainerProfileId == trainerId &&
            a.Status == "Approved" &&
            (!excludeAppointmentId.HasValue ||
             a.Id != excludeAppointmentId.Value) &&
            startTime < a.StartTime.AddMinutes(a.DurationMinutes) &&
            endTime > a.StartTime);
    }

    // GET: /TrainerAppointments
    [HttpGet]
    public async Task<IActionResult> Index(
        string? status,
        string? search,
        string? period)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        var query = TrainerAppointments(trainer.Id)
            .Include(a => a.Client)
                .ThenInclude(c => c.User)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) &&
            status != "All")
        {
            query = query.Where(a => a.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            query = query.Where(a =>
                a.Client.User.FullName.Contains(search) ||
                (a.Client.User.Email != null &&
                 a.Client.User.Email.Contains(search)));
        }

        var now = DateTime.Now;

        if (period == "Upcoming")
        {
            query = query.Where(a =>
                a.StartTime >= now &&
                (a.Status == "Pending" || a.Status == "Approved"));
        }
        else if (period == "Past")
        {
            query = query.Where(a =>
                a.StartTime < now ||
                a.Status == "Completed" ||
                a.Status == "NoShow");
        }

        ViewBag.SelectedStatus = status ?? "All";
        ViewBag.Search = search;
        ViewBag.Period = period ?? "All";

        ViewBag.PendingCount = await TrainerAppointments(trainer.Id)
            .CountAsync(a => a.Status == "Pending");

        ViewBag.UpcomingCount = await TrainerAppointments(trainer.Id)
            .CountAsync(a =>
                a.Status == "Approved" &&
                a.StartTime >= now);

        ViewBag.TodayCount = await TrainerAppointments(trainer.Id)
            .CountAsync(a =>
                a.Status == "Approved" &&
                a.StartTime.Date == now.Date);

        ViewBag.CompletedCount = await TrainerAppointments(trainer.Id)
            .CountAsync(a => a.Status == "Completed");

        var appointments = await query
            .OrderBy(a => a.StartTime)
            .ToListAsync();

        return View(appointments);
    }

    // POST: approve, reject, cancel, complete, or mark no-show
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(
        int id,
        string newStatus)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        var appointment = await TrainerAppointments(trainer.Id)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment is null)
            return NotFound();

        var allowedStatuses = new[]
        {
            "Approved", "Rejected", "Cancelled",
            "Completed", "NoShow"
        };

        if (!allowedStatuses.Contains(newStatus) ||
            !CanTransition(appointment.Status, newStatus))
        {
            TempData["Error"] = "This appointment status change is not allowed.";
            return RedirectToAction(nameof(Index));
        }

        if (newStatus == "Approved")
        {
            if (appointment.StartTime <= DateTime.Now)
            {
                TempData["Error"] =
                    "Only future appointments can be approved.";

                return RedirectToAction(nameof(Index));
            }

            if (await HasConflictAsync(
                    trainer.Id,
                    appointment.StartTime,
                    appointment.DurationMinutes,
                    appointment.Id))
            {
                TempData["Error"] =
                    "This appointment overlaps another approved appointment.";

                return RedirectToAction(nameof(Index));
            }
        }


        appointment.Status = newStatus;
        appointment.UpdatedAt = DateTime.UtcNow;

        var appointmentTime = appointment.StartTime
            .ToString("dd MMM yyyy, hh:mm tt");

        var notification = newStatus switch
        {
            "Approved" => (
                Title: "Appointment approved",
                Message: $"Your appointment on {appointmentTime} has been approved by your trainer."
            ),
            "Rejected" => (
                Title: "Appointment request rejected",
                Message: $"Your appointment request for {appointmentTime} has been rejected by your trainer."
            ),
            "Cancelled" => (
                Title: "Appointment cancelled",
                Message: $"Your trainer cancelled your appointment scheduled for {appointmentTime}."
            ),
            "Completed" => (
                Title: "Appointment completed",
                Message: $"Your appointment scheduled for {appointmentTime} has been marked as completed."
            ),
            "NoShow" => (
                Title: "Appointment status updated",
                Message: $"Your appointment scheduled for {appointmentTime} has been marked as a no-show."
            ),
            _ => (
                Title: "Appointment updated",
                Message: "Your trainer updated your appointment."
            )
        };

        AddClientNotification(
            appointment.ClientProfileId,
            notification.Title,
            notification.Message);

        await _context.SaveChangesAsync();


        TempData["Success"] = newStatus switch
        {
            "Approved" => "Appointment approved.",
            "Rejected" => "Appointment request rejected.",
            "Cancelled" => "Appointment cancelled.",
            "Completed" => "Appointment marked as completed.",
            "NoShow" => "Appointment marked as no-show.",
            _ => "Appointment updated."
        };

        return RedirectToAction(nameof(Index));
    }

    // GET: /TrainerAppointments/Reschedule/5
    [HttpGet]
    public async Task<IActionResult> Reschedule(int id)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        var appointment = await TrainerAppointments(trainer.Id)
            .Include(a => a.Client)
                .ThenInclude(c => c.User)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment is null)
            return NotFound();

        if (appointment.Status is not ("Pending" or "Approved"))
        {
            TempData["Error"] =
                "Only pending or approved appointments can be rescheduled.";

            return RedirectToAction(nameof(Index));
        }

        var model = new AppointmentRescheduleViewModel
        {
            AppointmentId = appointment.Id,
            ClientName = appointment.Client.User.FullName,
            StartTime = appointment.StartTime,
            DurationMinutes = appointment.DurationMinutes
        };

        return View(model);
    }

    // POST: reschedule an appointment
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reschedule(
        int id,
        AppointmentRescheduleViewModel model)
    {
        var trainer = await GetCurrentTrainerAsync();

        if (trainer is null)
            return Forbid();

        var appointment = await TrainerAppointments(trainer.Id)
            .Include(a => a.Client)
                .ThenInclude(c => c.User)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment is null)
            return NotFound();

        if (appointment.Status is not ("Pending" or "Approved"))
        {
            TempData["Error"] =
                "Only pending or approved appointments can be rescheduled.";

            return RedirectToAction(nameof(Index));
        }

        model.AppointmentId = appointment.Id;
        model.ClientName = appointment.Client.User.FullName;

        if (model.StartTime <= DateTime.Now)
        {
            ModelState.AddModelError(
                nameof(model.StartTime),
                "Choose a future date and time.");
        }

        if (model.DurationMinutes < 15 ||
            model.DurationMinutes > 180)
        {
            ModelState.AddModelError(
                nameof(model.DurationMinutes),
                "Duration must be between 15 and 180 minutes.");
        }

        if (ModelState.IsValid &&
            await HasConflictAsync(
                trainer.Id,
                model.StartTime,
                model.DurationMinutes,
                appointment.Id))
        {
            ModelState.AddModelError(
                nameof(model.StartTime),
                "The selected time overlaps another approved appointment.");
        }

        if (!ModelState.IsValid)
            return View(model);


        appointment.StartTime = model.StartTime;
        appointment.DurationMinutes = model.DurationMinutes;
        appointment.UpdatedAt = DateTime.UtcNow;

        AddClientNotification(
            appointment.ClientProfileId,
            "Appointment rescheduled",
            $"Your trainer rescheduled your appointment to {appointment.StartTime:dd MMM yyyy, hh:mm tt} ({appointment.DurationMinutes} minutes).");

        await _context.SaveChangesAsync();

        TempData["Success"] = "Appointment rescheduled successfully.";

        return RedirectToAction(nameof(Index));
    }
}