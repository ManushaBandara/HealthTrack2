
using System.ComponentModel.DataAnnotations;

namespace HealthTrack.Models;

public class DietMeal
{
    public int Id { get; set; }

    [Required]
    public int DietPlanId { get; set; }
    public DietPlan DietPlan { get; set; } = null!;

    [Required]
    [StringLength(30)]
    public string MealType { get; set; } = "Breakfast";

    [Required]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    [StringLength(100)]
    public string? PortionSize { get; set; }

    [Range(0, 10000)]
    public int Calories { get; set; }

    [Range(0, 1000)]
    public decimal ProteinGrams { get; set; }

    [Range(0, 1000)]
    public decimal CarbsGrams { get; set; }

    [Range(0, 1000)]
    public decimal FatGrams { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public int Order { get; set; }
}