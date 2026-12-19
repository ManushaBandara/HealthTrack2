
using System.Security.Claims;
using HealthTrack.Data;
using HealthTrack.Models;
using HealthTrack.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Client")]
public class ProgressController : Controller
{
    private readonly ApplicationDbContext _context;

    public ProgressController(ApplicationDbContext context)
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

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        var entries = await _context.ClientProgressEntries
            .Where(e => e.ClientProfileId == client.Id)
            .OrderByDescending(e => e.RecordedAt)
            .ThenByDescending(e => e.Id)
            .ToListAsync();

        var chronological = entries
            .OrderBy(e => e.RecordedAt)
            .ThenBy(e => e.Id)
            .ToList();

        ViewBag.EntryCount = entries.Count;
        ViewBag.LatestWeight = chronological.LastOrDefault()?.WeightKg;
        ViewBag.StartingWeight = chronological.FirstOrDefault()?.WeightKg;
        ViewBag.WeightChange = chronological.Count >= 2
            ? chronological[^1].WeightKg - chronological[0].WeightKg
            : (decimal?)null;

        return View(entries);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new ProgressEntryViewModel
        {
            RecordedAt = DateTime.Today,
            WeightKg = 70
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProgressEntryViewModel model)
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        if (model.RecordedAt.Date > DateTime.Today)
        {
            ModelState.AddModelError(
                nameof(model.RecordedAt),
                "The record date cannot be in the future.");
        }

        if (!ModelState.IsValid)
            return View(model);

        var entry = new ClientProgressEntry
        {
            ClientProfileId = client.Id,
            WeightKg = model.WeightKg,
            HeightCm = model.HeightCm,
            BodyFatPercentage = model.BodyFatPercentage,
            WaistCm = model.WaistCm,
            ChestCm = model.ChestCm,
            HipsCm = model.HipsCm,
            ArmCm = model.ArmCm,
            ThighCm = model.ThighCm,
            RecordedAt = model.RecordedAt.Date,
            Notes = string.IsNullOrWhiteSpace(model.Notes)
                ? null
                : model.Notes.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _context.ClientProgressEntries.Add(entry);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Your progress entry has been saved.";

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        var entry = await _context.ClientProgressEntries
            .FirstOrDefaultAsync(e =>
                e.Id == id && e.ClientProfileId == client.Id);

        if (entry is null)
            return NotFound();

        return View(new ProgressEntryViewModel
        {
            Id = entry.Id,
            WeightKg = entry.WeightKg,
            HeightCm = entry.HeightCm,
            BodyFatPercentage = entry.BodyFatPercentage,
            WaistCm = entry.WaistCm,
            ChestCm = entry.ChestCm,
            HipsCm = entry.HipsCm,
            ArmCm = entry.ArmCm,
            ThighCm = entry.ThighCm,
            RecordedAt = entry.RecordedAt,
            Notes = entry.Notes
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        ProgressEntryViewModel model)
    {
        if (id != model.Id)
            return BadRequest();

        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        var entry = await _context.ClientProgressEntries
            .FirstOrDefaultAsync(e =>
                e.Id == id && e.ClientProfileId == client.Id);

        if (entry is null)
            return NotFound();

        if (model.RecordedAt.Date > DateTime.Today)
        {
            ModelState.AddModelError(
                nameof(model.RecordedAt),
                "The record date cannot be in the future.");
        }

        if (!ModelState.IsValid)
            return View(model);

        entry.WeightKg = model.WeightKg;
        entry.HeightCm = model.HeightCm;
        entry.BodyFatPercentage = model.BodyFatPercentage;
        entry.WaistCm = model.WaistCm;
        entry.ChestCm = model.ChestCm;
        entry.HipsCm = model.HipsCm;
        entry.ArmCm = model.ArmCm;
        entry.ThighCm = model.ThighCm;
        entry.RecordedAt = model.RecordedAt.Date;
        entry.Notes = string.IsNullOrWhiteSpace(model.Notes)
            ? null
            : model.Notes.Trim();

        await _context.SaveChangesAsync();

        TempData["Success"] = "Your progress entry has been updated.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var client = await GetCurrentClientAsync();

        if (client is null)
            return Forbid();

        var entry = await _context.ClientProgressEntries
            .FirstOrDefaultAsync(e =>
                e.Id == id && e.ClientProfileId == client.Id);

        if (entry is null)
            return NotFound();

        _context.ClientProgressEntries.Remove(entry);
        await _context.SaveChangesAsync();

        TempData["Success"] = "The progress entry has been deleted.";

        return RedirectToAction(nameof(Index));
    }
}