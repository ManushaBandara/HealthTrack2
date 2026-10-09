using System.ComponentModel.DataAnnotations;

namespace HealthTrack.Models;

public class WorkoutPlanFormViewModel
{
    [Required]
    [StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [StringLength(1500)]
    public string? Description { get; set; }

    [Required]
    [StringLength(100)]
    public string Goal { get; set; } = string.Empty;

    [Required]
    public string DifficultyLevel { get; set; } = "Beginner";

    [Range(1, 52)]
    public int DurationWeeks { get; set; } = 4;

    // One exercise per line:
    // Name | Sets | Reps | Rest seconds | Optional notes
    [Required]
    public string ExercisesText { get; set; } = string.Empty;
}