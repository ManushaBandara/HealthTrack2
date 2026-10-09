namespace HealthTrack.Models;

public class ClientProfile
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public ApplicationUser User { get; set; } = null!;

    public DateTime? DateOfBirth { get; set; }

    public decimal? HeightCm { get; set; }

    public string? Gender { get; set; }

    public int? TrainerId { get; set; }

    public TrainerProfile? Trainer { get; set; }

    public string? RequestedTrainerUserId { get; set; }

    public string TrainerRequestStatus { get; set; } = "None";
}