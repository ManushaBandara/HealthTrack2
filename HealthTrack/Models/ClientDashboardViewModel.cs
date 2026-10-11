
namespace HealthTrack.Models;

public class ClientDashboardViewModel
{
    public string FullName { get; set; } = string.Empty;

    public string TrainerName { get; set; } = "No trainer assigned";
    public string? TrainerSpecialization { get; set; }

    public decimal? CurrentWeightKg { get; set; }
    public decimal? MonthlyWeightChangeKg { get; set; }
    public decimal? BMI { get; set; }

    public int ActiveWorkoutPlanCount { get; set; }
    public int CompletedWorkoutPlanCount { get; set; }

    public int ActiveDietPlanCount { get; set; }
    public string? DietPlanTitle { get; set; }
    public int? DailyCalorieTarget { get; set; }
    public int PlannedMealCalories { get; set; }

    public List<ClientDashboardMealViewModel> Meals { get; set; } = new();

    public DateTime? NextAppointmentDate { get; set; }
    public string? NextAppointmentTrainerName { get; set; }
    public string? NextAppointmentStatus { get; set; }
}

public class ClientDashboardMealViewModel
{
    public string MealType { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Calories { get; set; }
    public string? PortionSize { get; set; }
}
