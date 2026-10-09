
namespace HealthTrack.Models;

public class AdminReportsViewModel
{
    public string ReportType { get; set; } = "Overview";

    public DateTime? DateFrom { get; set; }

    public DateTime? DateTo { get; set; }

    public int TotalUsers { get; set; }

    public int TotalClients { get; set; }

    public int TotalTrainers { get; set; }

    public int LockedAccounts { get; set; }

    public int TotalAppointments { get; set; }

    public int PendingAppointments { get; set; }

    public int ApprovedAppointments { get; set; }

    public int CompletedAppointments { get; set; }

    public int CancelledAppointments { get; set; }

    public int RejectedAppointments { get; set; }

    public int NoShowAppointments { get; set; }

    public List<ReportRowViewModel> Rows { get; set; } = [];
}

