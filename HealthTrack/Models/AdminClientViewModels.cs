using Microsoft.AspNetCore.Mvc.Rendering;

namespace HealthTrack.Models;

public class AdminClientsViewModel
{
    public string Search { get; set; } = string.Empty;
    public string StatusFilter { get; set; } = string.Empty;
    public string RequestFilter { get; set; } = string.Empty;

    public int CurrentPage { get; set; } = 1;
    public int TotalPages { get; set; }
    public int TotalClients { get; set; }
    public int PendingRequests { get; set; }

    public List<SelectListItem> TrainerOptions { get; set; } = [];
    public List<AdminClientItemViewModel> Clients { get; set; } = [];
}

public class AdminClientItemViewModel
{
    public int ProfileId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    public string AssignedTrainerProfileId { get; set; } = string.Empty;
    public string AssignedTrainerName { get; set; } = "Unassigned";

    public string RequestedTrainerUserId { get; set; } = string.Empty;
    public string RequestedTrainerName { get; set; } = string.Empty;
    public string TrainerRequestStatus { get; set; } = "None";

    public DateTime CreatedAt { get; set; }
    public bool IsLockedOut { get; set; }
}