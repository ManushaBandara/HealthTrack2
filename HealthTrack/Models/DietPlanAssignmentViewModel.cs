
using System.ComponentModel.DataAnnotations;

namespace HealthTrack.ViewModels;

public class DietPlanAssignmentViewModel
{
    public int DietPlanId { get; set; }

    public string PlanTitle { get; set; } = string.Empty;

    public List<int> SelectedClientIds { get; set; } = new();

    public List<DietPlanClientOption> Clients { get; set; } = new();
}

public class DietPlanClientOption
{
    public int ClientProfileId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public bool IsSelected { get; set; }
}