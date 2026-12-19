
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Models;

public class ClientProgressEntry
{
    public int Id { get; set; }

    [Required]
    public int ClientProfileId { get; set; }

    public ClientProfile Client { get; set; } = null!;

    [Required]
    [Range(typeof(decimal), "1", "500")]
    [Precision(6, 2)]
    public decimal WeightKg { get; set; }

    [Range(typeof(decimal), "50", "300")]
    [Precision(6, 2)]
    public decimal? HeightCm { get; set; }

    [Range(typeof(decimal), "1", "100")]
    [Precision(5, 2)]
    public decimal? BodyFatPercentage { get; set; }

    [Range(typeof(decimal), "1", "300")]
    [Precision(6, 2)]
    public decimal? WaistCm { get; set; }

    [Range(typeof(decimal), "1", "300")]
    [Precision(6, 2)]
    public decimal? ChestCm { get; set; }

    [Range(typeof(decimal), "1", "300")]
    [Precision(6, 2)]
    public decimal? HipsCm { get; set; }

    [Range(typeof(decimal), "1", "150")]
    [Precision(5, 2)]
    public decimal? ArmCm { get; set; }

    [Range(typeof(decimal), "1", "200")]
    [Precision(5, 2)]
    public decimal? ThighCm { get; set; }

    [Required]
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;

    [StringLength(1000)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}