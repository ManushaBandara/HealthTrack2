
using HealthTrack.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HealthTrack.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<ClientProfile> ClientProfiles => Set<ClientProfile>();
    public DbSet<TrainerProfile> TrainerProfiles => Set<TrainerProfile>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    public DbSet<WorkoutPlan> WorkoutPlans => Set<WorkoutPlan>();
    public DbSet<WorkoutExercise> WorkoutExercises => Set<WorkoutExercise>();

    public DbSet<ClientWorkoutPlan> ClientWorkoutPlans
        => Set<ClientWorkoutPlan>();

    public DbSet<DietPlan> DietPlans => Set<DietPlan>();
    public DbSet<DietMeal> DietMeals => Set<DietMeal>();
    public DbSet<ClientDietPlan> ClientDietPlans => Set<ClientDietPlan>();

    public DbSet<ClientProgressEntry> ClientProgressEntries
    { get; set; }

    public DbSet<ClientNotification> ClientNotifications
        => Set<ClientNotification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ClientProfile>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.User)
                .WithOne(x => x.ClientProfile)
                .HasForeignKey<ClientProfile>(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Trainer)
                .WithMany(x => x.Clients)
                .HasForeignKey(x => x.TrainerId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.Property(x => x.HeightCm)
                .HasPrecision(5, 2);
        });

        builder.Entity<TrainerProfile>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.User)
                .WithOne(x => x.TrainerProfile)
                .HasForeignKey<TrainerProfile>(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Appointment>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.Client)
                .WithMany()
                .HasForeignKey(x => x.ClientProfileId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(x => x.Trainer)
                .WithMany()
                .HasForeignKey(x => x.TrainerProfileId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.Property(x => x.Status)
                .HasMaxLength(30)
                .IsRequired();

            entity.HasIndex(x => x.StartTime);
            entity.HasIndex(x => x.Status);
        });

        builder.Entity<WorkoutPlan>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.Trainer)
                .WithMany()
                .HasForeignKey(x => x.TrainerProfileId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.Property(x => x.Title)
                .HasMaxLength(120)
                .IsRequired();

            entity.Property(x => x.Goal)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(x => x.DifficultyLevel)
                .HasMaxLength(20)
                .IsRequired();

            entity.HasIndex(x => x.TrainerProfileId);
        });

        builder.Entity<WorkoutExercise>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.WorkoutPlan)
                .WithMany(x => x.Exercises)
                .HasForeignKey(x => x.WorkoutPlanId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(x => x.Name)
                .HasMaxLength(120)
                .IsRequired();

            entity.HasIndex(x => new
            {
                x.WorkoutPlanId,
                x.Order
            });
        });

        builder.Entity<ClientWorkoutPlan>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.WorkoutPlan)
                .WithMany(x => x.Assignments)
                .HasForeignKey(x => x.WorkoutPlanId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Client)
                .WithMany()
                .HasForeignKey(x => x.ClientProfileId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.Property(x => x.Status)
                .HasMaxLength(20)
                .IsRequired();

            entity.HasIndex(x => new
            {
                x.WorkoutPlanId,
                x.ClientProfileId
            }).IsUnique();

            entity.HasIndex(x => x.ClientProfileId);
        });

        builder.Entity<DietPlan>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.Trainer)
                .WithMany()
                .HasForeignKey(x => x.TrainerProfileId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.Property(x => x.Title)
                .HasMaxLength(120)
                .IsRequired();

            entity.Property(x => x.Goal)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(x => x.DailyProteinTarget)
                .HasPrecision(7, 2);

            entity.Property(x => x.DailyCarbsTarget)
                .HasPrecision(7, 2);

            entity.Property(x => x.DailyFatTarget)
                .HasPrecision(7, 2);

            entity.HasIndex(x => x.TrainerProfileId);
        });

        builder.Entity<DietMeal>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.DietPlan)
                .WithMany(x => x.Meals)
                .HasForeignKey(x => x.DietPlanId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(x => x.MealType)
                .HasMaxLength(30)
                .IsRequired();

            entity.Property(x => x.Name)
                .HasMaxLength(120)
                .IsRequired();

            entity.Property(x => x.ProteinGrams)
                .HasPrecision(7, 2);

            entity.Property(x => x.CarbsGrams)
                .HasPrecision(7, 2);

            entity.Property(x => x.FatGrams)
                .HasPrecision(7, 2);

            entity.HasIndex(x => new
            {
                x.DietPlanId,
                x.Order
            });
        });

        builder.Entity<ClientDietPlan>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.DietPlan)
                .WithMany(x => x.Assignments)
                .HasForeignKey(x => x.DietPlanId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Client)
                .WithMany()
                .HasForeignKey(x => x.ClientProfileId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.Property(x => x.Status)
                .HasMaxLength(20)
                .IsRequired();

            entity.HasIndex(x => new
            {
                x.DietPlanId,
                x.ClientProfileId
            }).IsUnique();

            entity.HasIndex(x => x.ClientProfileId);
        });

        builder.Entity<ClientProgressEntry>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.Client)
                .WithMany()
                .HasForeignKey(x => x.ClientProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(x => x.WeightKg)
                .HasPrecision(6, 2);

            entity.Property(x => x.BodyFatPercentage)
                .HasPrecision(5, 2);

            entity.Property(x => x.WaistCm)
                .HasPrecision(6, 2);

            entity.Property(x => x.ChestCm)
                .HasPrecision(6, 2);

            entity.Property(x => x.HipsCm)
                .HasPrecision(6, 2);

            entity.Property(x => x.ArmCm)
                .HasPrecision(5, 2);

            entity.Property(x => x.ThighCm)
                .HasPrecision(5, 2);

            entity.Property(x => x.Notes)
                .HasMaxLength(1000);

            entity.HasIndex(x => new
            {
                x.ClientProfileId,
                x.RecordedAt
            });
        });

        builder.Entity<ClientNotification>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.Client)
                .WithMany()
                .HasForeignKey(x => x.ClientProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(x => x.Title)
                .HasMaxLength(80)
                .IsRequired();

            entity.Property(x => x.Message)
                .HasMaxLength(1000)
                .IsRequired();

            entity.Property(x => x.Type)
                .HasMaxLength(40)
                .IsRequired();

            entity.Property(x => x.RecipientUserId)
                .HasMaxLength(450);

            entity.HasIndex(x => new
            {
                x.ClientProfileId,
                x.IsRead,
                x.CreatedAt
            });

            // Index for Trainer/Admin notifications by Identity user.
            entity.HasIndex(x => new
            {
                x.RecipientUserId,
                x.IsRead,
                x.CreatedAt
            });
        });
    }
}
