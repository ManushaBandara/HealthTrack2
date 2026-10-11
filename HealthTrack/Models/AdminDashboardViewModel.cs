
namespace HealthTrack.Models;

public class AdminDashboardViewModel
{
    public int TotalUsers { get; set; }
    public int ActiveTrainers { get; set; }
    public int RegisteredClients { get; set; }
    public int TotalAppointments { get; set; }
    public int UpcomingAppointments { get; set; }
    public int AssignedClients { get; set; }
    public int UnassignedClients { get; set; }

    public int TotalRegistrationsInPeriod { get; set; }

    public List<string> RegistrationLabels { get; set; } = new();
    public List<int> RegistrationCounts { get; set; } = new();

    public int ClientCount { get; set; }
    public int TrainerCount { get; set; }
    public int AdminCount { get; set; }

    public List<AdminRecentRegistrationViewModel> RecentRegistrations
    {
        get;
        set;
    } = new();
}

public class AdminRecentRegistrationViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "User";
    public DateTime CreatedAt { get; set; }
}
