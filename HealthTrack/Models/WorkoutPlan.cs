using System.ComponentModel.DataAnnotations;

namespace HealthTrack.Models;

public class WorkoutPlan
{
    public int Id { get; set; }

    [Required]
    public int TrainerProfileId { get; set; }

    public TrainerProfile Trainer { get; set; } = null!;

    [Required]
    [StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [StringLength(1500)]
    public string? Description { get; set; }

    [Required]
    [StringLength(100)]
    public string Goal { get; set; } = string.Empty;

    [Required]
    [StringLength(20)]
    public string DifficultyLevel { get; set; } = "Beginner";

    [Range(1, 52)]
    public int DurationWeeks { get; set; } = 4;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<WorkoutExercise> Exercises { get; set; }
        = new List<WorkoutExercise>();

    public ICollection<ClientWorkoutPlan> Assignments { get; set; }
        = new List<ClientWorkoutPlan>();
}