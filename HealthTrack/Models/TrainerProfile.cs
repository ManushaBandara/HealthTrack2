namespace HealthTrack.Models;

public class TrainerProfile
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public ApplicationUser User { get; set; } = null!;

    public string? Specialization { get; set; }

    public string? Bio { get; set; }

    public ICollection<ClientProfile> Clients { get; set; } = new List<ClientProfile>();
}