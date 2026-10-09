namespace HealthTrack.Models;

public class AssignWorkoutPlanViewModel
{
    public int WorkoutPlanId { get; set; }

    public string PlanTitle { get; set; } = string.Empty;

    public List<int> SelectedClientIds { get; set; } = new();

    public List<ClientAssignmentOption> Clients { get; set; } = new();
}

public class ClientAssignmentOption
{
    public int ClientProfileId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public bool IsSelected { get; set; }
}