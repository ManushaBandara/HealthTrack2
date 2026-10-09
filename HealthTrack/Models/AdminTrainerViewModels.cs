using System.ComponentModel.DataAnnotations;

namespace HealthTrack.Models;

public class AdminTrainersViewModel
{
    public string Search { get; set; } = string.Empty;
    public string StatusFilter { get; set; } = string.Empty;

    public int CurrentPage { get; set; } = 1;
    public int TotalPages { get; set; }
    public int TotalTrainers { get; set; }

    public List<AdminTrainerItemViewModel> Trainers { get; set; } = [];
}

public class AdminTrainerItemViewModel
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public int AssignedClients { get; set; }
    public bool IsLockedOut { get; set; }
}

public class TrainerCreateViewModel
{
    [Required]
    [StringLength(100)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 8)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
    [Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string Specialization { get; set; } = string.Empty;

    [StringLength(1000)]
    public string Bio { get; set; } = string.Empty;
}

public class TrainerEditViewModel
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string Specialization { get; set; } = string.Empty;

    [StringLength(1000)]
    public string Bio { get; set; } = string.Empty;
}