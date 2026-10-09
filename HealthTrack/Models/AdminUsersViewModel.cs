
using Microsoft.AspNetCore.Identity;

namespace HealthTrack.Models;

public class AdminUsersViewModel
{
    public string Search { get; set; } = string.Empty;
    public string RoleFilter { get; set; } = string.Empty;
    public string StatusFilter { get; set; } = string.Empty;

    public int CurrentPage { get; set; } = 1;
    public int TotalPages { get; set; }
    public int TotalUsers { get; set; }

    public List<AdminUserItemViewModel> Users { get; set; } = [];
}

public class AdminUserItemViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "Client";
    public DateTime CreatedAt { get; set; }
    public bool IsLockedOut { get; set; }
    public bool EmailConfirmed { get; set; }
}

