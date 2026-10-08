using HealthTrack.Models;
using Microsoft.AspNetCore.Identity;

namespace HealthTrack.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(
        IServiceProvider services)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

        string[] roles =
        [
            "Admin",
            "Trainer",
            "Client"
        ];

        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        await CreateUserAsync(
            userManager,
            "admin@healthtrack.com",
            "System Administrator",
            "Admin");

        await CreateUserAsync(
            userManager,
            "trainer@healthtrack.com",
            "Alex Trainer",
            "Trainer");

        await CreateUserAsync(
            userManager,
            "client@healthtrack.com",
            "John Client",
            "Client");
    }

    private static async Task CreateUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string fullName,
        string role)
    {
        var existingUser = await userManager.FindByEmailAsync(email);

        if (existingUser != null)
        {
            if (!await userManager.IsInRoleAsync(existingUser, role))
            {
                await userManager.AddToRoleAsync(existingUser, role);
            }

            return;
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(
            user,
            "HealthTrack123");

        if (!result.Succeeded)
        {
            var errors = string.Join(
                ", ",
                result.Errors.Select(x => x.Description));

            throw new InvalidOperationException(
                $"Could not create {email}: {errors}");
        }

        await userManager.AddToRoleAsync(user, role);
    }
}