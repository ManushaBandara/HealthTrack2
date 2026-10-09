using HealthTrack.Models;

namespace HealthTrack.Models;

public class TrainerClientsViewModel
{
    public string Search { get; set; } = "";

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 10;

    public int TotalClients { get; set; }

    public int TotalPages { get; set; }

    public int ClientsWithHeight { get; set; }

    public List<ClientProfile> Clients { get; set; } = [];
}