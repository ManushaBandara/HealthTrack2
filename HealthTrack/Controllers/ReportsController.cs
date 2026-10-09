using System.Globalization;
using System.Text;
using HealthTrack.Data;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Controllers;

[Authorize(Roles = "Admin")]
public class ReportsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    private static readonly string[] ReportTypes =
    [
        "Overview",
        "Appointments",
        "Clients",
        "Trainers"
    ];

    public ReportsController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string reportType = "Overview",
        DateTime? dateFrom = null,
        DateTime? dateTo = null)
    {
        reportType = NormalizeReportType(reportType);

        var model = await BuildReportAsync(reportType, dateFrom, dateTo);

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv(
        string reportType = "Overview",
        DateTime? dateFrom = null,
        DateTime? dateTo = null)
    {
        reportType = NormalizeReportType(reportType);

        if (dateFrom.HasValue && dateTo.HasValue &&
            dateFrom.Value.Date > dateTo.Value.Date)
        {
            return BadRequest("The start date must not be after the end date.");
        }

        var model = await BuildReportAsync(reportType, dateFrom, dateTo);

        var csv = new StringBuilder();

        switch (reportType)
        {
            case "Appointments":
                AddCsvRow(csv, "Appointment ID", "Client", "Client Email",
                    "Trainer", "Start Time", "Duration Minutes", "Status", "Notes");

                foreach (var row in model.Rows)
                {
                    AddCsvRow(csv, row.Reference, row.Name, row.Email,
                        row.Category, FormatDate(row.Date), row.Status,
                        row.Details);
                }
                break;

            case "Clients":
                AddCsvRow(csv, "User ID", "Client", "Email",
                    "Assigned Trainer", "Account Status", "Registered At");

                foreach (var row in model.Rows)
                {
                    AddCsvRow(csv, row.Reference, row.Name, row.Email,
                        row.Category, row.Status, FormatDate(row.Date));
                }
                break;

            case "Trainers":
                AddCsvRow(csv, "User ID", "Trainer", "Email",
                    "Specialization", "Assigned Clients", "Account Status",
                    "Registered At");

                foreach (var row in model.Rows)
                {
                    AddCsvRow(csv, row.Reference, row.Name, row.Email,
                        row.Category, row.Details, row.Status, FormatDate(row.Date));
                }
                break;

            default:
                AddCsvRow(csv, "Metric", "Value");
                AddCsvRow(csv, "Total Users", model.TotalUsers.ToString());
                AddCsvRow(csv, "Total Clients", model.TotalClients.ToString());
                AddCsvRow(csv, "Total Trainers", model.TotalTrainers.ToString());
                AddCsvRow(csv, "Locked Accounts", model.LockedAccounts.ToString());
                AddCsvRow(csv, "Total Appointments", model.TotalAppointments.ToString());
                AddCsvRow(csv, "Pending Appointments", model.PendingAppointments.ToString());
                AddCsvRow(csv, "Approved Appointments", model.ApprovedAppointments.ToString());
                AddCsvRow(csv, "Completed Appointments", model.CompletedAppointments.ToString());
                AddCsvRow(csv, "Cancelled Appointments", model.CancelledAppointments.ToString());
                AddCsvRow(csv, "Rejected Appointments", model.RejectedAppointments.ToString());
                AddCsvRow(csv, "No-show Appointments", model.NoShowAppointments.ToString());
                break;
        }

        // UTF-8 BOM improves compatibility with Excel.
        var bytes = Encoding.UTF8.GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(csv.ToString()))
            .ToArray();

        var fileName =
            $"healthtrack-{reportType.ToLowerInvariant()}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv";

        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    private async Task<AdminReportsViewModel> BuildReportAsync(
        string reportType,
        DateTime? dateFrom,
        DateTime? dateTo)
    {
        var clients = await _userManager.GetUsersInRoleAsync("Client");
        var trainers = await _userManager.GetUsersInRoleAsync("Trainer");
        var admins = await _userManager.GetUsersInRoleAsync("Admin");

        var allUsers = clients.Concat(trainers).Concat(admins)
            .DistinctBy(u => u.Id)
            .ToList();

        var profiles = await _db.ClientProfiles
            .AsNoTracking()
            .Include(c => c.User)
            .Include(c => c.Trainer)
                .ThenInclude(t => t!.User)
            .ToListAsync();

        var trainerProfiles = await _db.TrainerProfiles
            .AsNoTracking()
            .Include(t => t.User)
            .Include(t => t.Clients)
            .ToListAsync();

        var appointmentsQuery = _db.Appointments
            .AsNoTracking()
            .Include(a => a.Client).ThenInclude(c => c.User)
            .Include(a => a.Trainer).ThenInclude(t => t.User)
            .AsQueryable();

        if (dateFrom.HasValue)
        {
            appointmentsQuery = appointmentsQuery.Where(a =>
                a.StartTime >= dateFrom.Value.Date);
        }

        if (dateTo.HasValue)
        {
            var endExclusive = dateTo.Value.Date.AddDays(1);
            appointmentsQuery = appointmentsQuery.Where(a =>
                a.StartTime < endExclusive);
        }

        var appointments = await appointmentsQuery
            .OrderByDescending(a => a.StartTime)
            .ToListAsync();

        var model = new AdminReportsViewModel
        {
            ReportType = reportType,
            DateFrom = dateFrom,
            DateTo = dateTo,

            TotalUsers = allUsers.Count,
            TotalClients = clients.Count,
            TotalTrainers = trainers.Count,

            LockedAccounts = allUsers.Count(u =>
                u.LockoutEnd.HasValue &&
                u.LockoutEnd.Value > DateTimeOffset.UtcNow),

            TotalAppointments = appointments.Count,
            PendingAppointments = appointments.Count(a => a.Status == "Pending"),
            ApprovedAppointments = appointments.Count(a => a.Status == "Approved"),
            CompletedAppointments = appointments.Count(a => a.Status == "Completed"),
            CancelledAppointments = appointments.Count(a => a.Status == "Cancelled"),
            RejectedAppointments = appointments.Count(a => a.Status == "Rejected"),
            NoShowAppointments = appointments.Count(a => a.Status == "NoShow")
        };

        switch (reportType)
        {
            case "Appointments":
                model.Rows = appointments.Select(a => new ReportRowViewModel
                {
                    Reference = a.Id.ToString(),
                    Name = a.Client.User.FullName,
                    Email = a.Client.User.Email ?? "",
                    Category = a.Trainer.User.FullName,
                    Date = a.StartTime,
                    Status = a.DurationMinutes.ToString(CultureInfo.InvariantCulture),
                    Details = a.Notes ?? ""
                }).ToList();
                break;

            case "Clients":
                model.Rows = profiles
                    .Where(c => !dateFrom.HasValue ||
                                c.User.CreatedAt >= dateFrom.Value.Date)
                    .Where(c => !dateTo.HasValue ||
                                c.User.CreatedAt < dateTo.Value.Date.AddDays(1))
                    .Select(c => new ReportRowViewModel
                    {
                        Reference = c.UserId,
                        Name = c.User.FullName,
                        Email = c.User.Email ?? "",
                        Category = c.Trainer?.User.FullName ?? "Unassigned",
                        Status = IsLocked(c.User.LockoutEnd) ? "Locked" : "Active",
                        Date = c.User.CreatedAt
                    })
                    .ToList();
                break;

            case "Trainers":
                model.Rows = trainerProfiles
                    .Where(t => !dateFrom.HasValue ||
                                t.User.CreatedAt >= dateFrom.Value.Date)
                    .Where(t => !dateTo.HasValue ||
                                t.User.CreatedAt < dateTo.Value.Date.AddDays(1))
                    .Select(t => new ReportRowViewModel
                    {
                        Reference = t.UserId,
                        Name = t.User.FullName,
                        Email = t.User.Email ?? "",
                        Category = t.Specialization ?? "",
                        Details = t.Clients.Count.ToString(CultureInfo.InvariantCulture),
                        Status = IsLocked(t.User.LockoutEnd) ? "Locked" : "Active",
                        Date = t.User.CreatedAt
                    })
                    .ToList();
                break;
        }

        return model;
    }

    private static bool IsLocked(DateTimeOffset? lockoutEnd) =>
        lockoutEnd.HasValue && lockoutEnd.Value > DateTimeOffset.UtcNow;

    private static string NormalizeReportType(string? reportType) =>
        ReportTypes.FirstOrDefault(t =>
            string.Equals(t, reportType, StringComparison.OrdinalIgnoreCase))
        ?? "Overview";

    private static string FormatDate(DateTime? date) =>
        date?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "";

    private static void AddCsvRow(StringBuilder csv, params string[] values)
    {
        csv.AppendLine(string.Join(",", values.Select(EscapeCsv)));
    }

    private static string EscapeCsv(string? value)
    {
        value ??= "";

        // Mitigate spreadsheet formula injection for untrusted text.
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}