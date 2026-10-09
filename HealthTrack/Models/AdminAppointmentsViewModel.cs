
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HealthTrack.Models;

public class AdminAppointmentsViewModel
{
    public string Search { get; set; } = "";
    public string StatusFilter { get; set; } = "";
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }

    public int TotalAppointments { get; set; }
    public int PendingAppointments { get; set; }
    public int UpcomingAppointments { get; set; }
    public int CompletedAppointments { get; set; }

    public List<SelectListItem> TrainerOptions { get; set; } = [];
    public List<Appointment> Appointments { get; set; } = [];
}