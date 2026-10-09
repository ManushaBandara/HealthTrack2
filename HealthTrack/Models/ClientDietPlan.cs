
using System.ComponentModel.DataAnnotations;

namespace HealthTrack.Models;

public class ClientDietPlan
{
    public int Id { get; set; }

    [Required]
    public int DietPlanId { get; set; }
    public DietPlan DietPlan { get; set; } = null!;

    [Required]
    public int ClientProfileId { get; set; }
    public ClientProfile Client { get; set; } = null!;

    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

    [Required]
    [StringLength(20)]
    public string Status { get; set; } = "Active";
}