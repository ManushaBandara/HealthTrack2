
using System;
using System.Collections.Generic;

namespace HealthTrack.Models;

public class TrainerDashboardViewModel
{
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Specialization { get; set; } = "";
    public string Bio { get; set; } = "";

    public int TotalClients { get; set; }
    public int TodayAppointments { get; set; }
    public int PendingAppointments { get; set; }
    public int UpcomingAppointments { get; set; }
    public int CompletedAppointments { get; set; }

    public List<Appointment> TodaySchedule { get; set; } = [];
    public List<Appointment> UpcomingSchedule { get; set; } = [];
    public List<Appointment> RecentAppointments { get; set; } = [];
    public List<ClientProfile> Clients { get; set; } = [];
}