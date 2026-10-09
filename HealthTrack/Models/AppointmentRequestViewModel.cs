
using System.ComponentModel.DataAnnotations;

namespace HealthTrack.ViewModels;

public class AppointmentRequestViewModel
{
    [Required]
    public DateTime StartTime { get; set; }

    [Range(30, 60, ErrorMessage = "Choose a valid appointment duration.")]
    public int DurationMinutes { get; set; } = 30;

    [StringLength(1000, ErrorMessage = "Notes cannot exceed 1000 characters.")]
    public string? Notes { get; set; }
}