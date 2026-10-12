
using System.Security.Claims;
using HealthTrack.Data;
using HealthTrack.Models;
using HealthTrack.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Client")]
public class ClientAppointmentsController : Controller
{
    private readonly ApplicationDbContext _context;

    public ClientAppointmentsController(ApplicationDbContext context)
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

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        var appointments = await _context.Appointments
            .Where(a => a.ClientProfileId == client.Id)
            .Include(a => a.Trainer)
                .ThenInclude(t => t.User)
            .OrderByDescending(a => a.StartTime)
            .ToListAsync();

        ViewBag.HasAssignedTrainer = client.TrainerId.HasValue;

        return View(appointments);
    }

    [HttpGet]
    public async Task<IActionResult> Request()
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        if (!client.TrainerId.HasValue)
        {
            TempData["Error"] =
                "You need an assigned trainer before requesting an appointment.";

            return RedirectToAction(nameof(Index));
        }

        var trainerExists = await _context.TrainerProfiles
            .AnyAsync(t => t.Id == client.TrainerId.Value);

        if (!trainerExists)
        {
            TempData["Error"] =
                "Your assigned trainer could not be found. Please contact support.";

            return RedirectToAction(nameof(Index));
        }

        return View(new AppointmentRequestViewModel
        {
            StartTime = DateTime.Now.AddDays(1)
                .Date.AddHours(9),
            DurationMinutes = 30
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Request(
        AppointmentRequestViewModel model)
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        if (!client.TrainerId.HasValue)
        {
            TempData["Error"] =
                "You need an assigned trainer before requesting an appointment.";

            return RedirectToAction(nameof(Index));
        }

        var trainerId = client.TrainerId.Value;

        var trainerExists = await _context.TrainerProfiles
            .AnyAsync(t => t.Id == trainerId);

        if (!trainerExists)
        {
            TempData["Error"] =
                "Your assigned trainer could not be found. Please contact support.";

            return RedirectToAction(nameof(Index));
        }

        if (model.StartTime <= DateTime.Now)
        {
            ModelState.AddModelError(
                nameof(model.StartTime),
                "Choose a future date and time.");
        }

        if (model.DurationMinutes is not (30 or 45 or 60))
        {
            ModelState.AddModelError(
                nameof(model.DurationMinutes),
                "Choose 30, 45, or 60 minutes.");
        }

        if (!ModelState.IsValid)
            return View(model);

        var requestedStart = model.StartTime;
        var requestedEnd = requestedStart.AddMinutes(model.DurationMinutes);

        // Only pending and approved appointments block a time slot.
        // Rejected and cancelled requests do not reserve the trainer's time.
        var existingAppointments = await _context.Appointments
            .Where(a =>
                a.TrainerProfileId == trainerId &&
                (a.Status == "Pending" || a.Status == "Approved") &&
                a.StartTime < requestedEnd)
            .ToListAsync();

        var hasConflict = existingAppointments.Any(a =>
        {
            var existingEnd = a.StartTime.AddMinutes(a.DurationMinutes);

            return requestedStart < existingEnd &&
                   requestedEnd > a.StartTime;
        });

        if (hasConflict)
        {
            ModelState.AddModelError(
                nameof(model.StartTime),
                "This time overlaps an existing appointment. Please choose another time.");

            return View(model);
        }

        var appointment = new Appointment
        {
            ClientProfileId = client.Id,
            TrainerProfileId = trainerId,
            StartTime = requestedStart,
            DurationMinutes = model.DurationMinutes,
            Notes = string.IsNullOrWhiteSpace(model.Notes)
                ? null
                : model.Notes.Trim(),
            Status = "Pending",
            CreatedAt = DateTime.UtcNow
        };


        _context.Appointments.Add(appointment);

        AddClientNotification(
            client.Id,
            "Appointment request received",
            $"Your appointment request for {appointment.StartTime:dd MMM yyyy, hh:mm tt} has been submitted and is waiting for your trainer's approval.");

        await _context.SaveChangesAsync();

        TempData["Success"] =
            "Your appointment request has been sent to your trainer.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a =>
                a.Id == id &&
                a.ClientProfileId == client.Id);

        if (appointment is null)
            return NotFound();

        var canCancelPending =
            appointment.Status == "Pending";

        var canCancelApproved =
            appointment.Status == "Approved" &&
            appointment.StartTime > DateTime.Now;

        if (!canCancelPending && !canCancelApproved)
        {
            TempData["Error"] =
                "This appointment can no longer be cancelled.";

            return RedirectToAction(nameof(Index));
        }


        appointment.Status = "Cancelled";
        appointment.UpdatedAt = DateTime.UtcNow;

        AddClientNotification(
            appointment.ClientProfileId,
            "Appointment cancelled",
            $"Your appointment scheduled for {appointment.StartTime:dd MMM yyyy, hh:mm tt} has been cancelled successfully.");

        await _context.SaveChangesAsync();


        TempData["Success"] = "Your appointment has been cancelled.";

        return RedirectToAction(nameof(Index));
    }
}