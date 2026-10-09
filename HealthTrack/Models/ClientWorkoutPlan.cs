using System.ComponentModel.DataAnnotations;

namespace HealthTrack.Models;

public class ClientWorkoutPlan
{
    public int Id { get; set; }

    [Required]
    public int WorkoutPlanId { get; set; }

    public WorkoutPlan WorkoutPlan { get; set; } = null!;

    [Required]
    public int ClientProfileId { get; set; }

    public ClientProfile Client { get; set; } = null!;

    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

    [Required]
    [StringLength(20)]
    public string Status { get; set; } = "Active";
}