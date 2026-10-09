
using System.ComponentModel.DataAnnotations;

namespace HealthTrack.Models;

public class DietPlan
{
    public int Id { get; set; }

    [Required]
    public int TrainerProfileId { get; set; }
    public TrainerProfile Trainer { get; set; } = null!;

    [Required]
    [StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string Goal { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    [Range(1, 52)]
    public int DurationWeeks { get; set; } = 4;

    [Range(0, 10000)]
    public int DailyCalorieTarget { get; set; } = 2000;

    [Range(0, 1000)]
    public decimal DailyProteinTarget { get; set; }

    [Range(0, 1500)]
    public decimal DailyCarbsTarget { get; set; }

    [Range(0, 1000)]
    public decimal DailyFatTarget { get; set; }

    [StringLength(100)]
    public string? DietaryPreference { get; set; }

    [StringLength(2000)]
    public string? Instructions { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<DietMeal> Meals { get; set; }
        = new List<DietMeal>();

    public ICollection<ClientDietPlan> Assignments { get; set; }
        = new List<ClientDietPlan>();
}