
namespace HealthTrack.Models;

public class ReportRowViewModel
{
    public string Reference { get; set; } = "";

    public string Name { get; set; } = "";

    public string Email { get; set; } = "";

    public string Category { get; set; } = "";

    public string Status { get; set; } = "";

    public string AppointmentStatus { get; set; } = "";

    public string Details { get; set; } = "";

    public DateTime? Date { get; set; }
}