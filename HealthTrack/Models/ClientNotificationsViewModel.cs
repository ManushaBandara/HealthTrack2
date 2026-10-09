
using HealthTrack.Models;

namespace HealthTrack.ViewModels;

public class ClientNotificationsViewModel
{
    public List<ClientNotification> Notifications { get; set; } = new();

    public string Filter { get; set; } = "all";

    public int TotalCount { get; set; }

    public int UnreadCount { get; set; }

    public int ReadCount { get; set; }
}