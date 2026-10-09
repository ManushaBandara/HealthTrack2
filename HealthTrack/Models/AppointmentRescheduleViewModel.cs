
using System.ComponentModel.DataAnnotations;

namespace HealthTrack.ViewModels;

public class AppointmentRescheduleViewModel
{
    public int AppointmentId { get; set; }

    public string ClientName { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Appointment date and time")]
    public DateTime StartTime { get; set; }

    [Required]
    [Range(15, 180)]
    [Display(Name = "Duration (minutes)")]
    public int DurationMinutes { get; set; } = 60;
}