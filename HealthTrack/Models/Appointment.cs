using System.ComponentModel.DataAnnotations;

namespace HealthTrack.Models;

public class Appointment
{
    public int Id { get; set; }

    [Required]
    public int ClientProfileId { get; set; }
    public ClientProfile Client { get; set; } = null!;

    [Required]
    public int TrainerProfileId { get; set; }
    public TrainerProfile Trainer { get; set; } = null!;

    [Required]
    public DateTime StartTime { get; set; }

    [Range(15, 180)]
    public int DurationMinutes { get; set; } = 60;

    [StringLength(500)]
    public string? Notes { get; set; }

    [Required]
    [StringLength(30)]
    public string Status { get; set; } = "Pending";

    [StringLength(500)]
    public string? AdminNotes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}