using System.ComponentModel.DataAnnotations;

namespace HealthTrack.Models;

public class WorkoutExercise
{
    public int Id { get; set; }

    [Required]
    public int WorkoutPlanId { get; set; }

    public WorkoutPlan WorkoutPlan { get; set; } = null!;

    [Required]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [Range(1, 20)]
    public int Sets { get; set; } = 3;

    [Required]
    [StringLength(30)]
    public string Reps { get; set; } = "10";

    [Range(0, 3600)]
    public int RestSeconds { get; set; } = 60;

    [StringLength(300)]
    public string? Notes { get; set; }

    public int Order { get; set; }
}