
using System.ComponentModel.DataAnnotations;

namespace HealthTrack.ViewModels;

public class ProgressEntryViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Enter your weight.")]
    [Range(typeof(decimal), "1", "500")]
    public decimal WeightKg { get; set; }

    [Range(typeof(decimal), "50", "300")]
    public decimal? HeightCm { get; set; }

    [Range(typeof(decimal), "1", "100")]
    public decimal? BodyFatPercentage { get; set; }

    [Range(typeof(decimal), "1", "300")]
    public decimal? WaistCm { get; set; }

    [Range(typeof(decimal), "1", "300")]
    public decimal? ChestCm { get; set; }

    [Range(typeof(decimal), "1", "300")]
    public decimal? HipsCm { get; set; }

    [Range(typeof(decimal), "1", "150")]
    public decimal? ArmCm { get; set; }

    [Range(typeof(decimal), "1", "200")]
    public decimal? ThighCm { get; set; }

    [Required]
    public DateTime RecordedAt { get; set; } = DateTime.Today;

    [StringLength(1000)]
    public string? Notes { get; set; }
}