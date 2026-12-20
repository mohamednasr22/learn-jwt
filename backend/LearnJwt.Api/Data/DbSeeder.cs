using LearnJwt.Api.Auth;
using LearnJwt.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LearnJwt.Api.Data;

public static class DbSeeder
{
    /// <summary>Applies migrations, creates the roles and, in Development, two demo accounts.</summary>
    public static async Task SeedAsync(IServiceProvider services, bool includeDemoUsers)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;

        await sp.GetRequiredService<AppDbContext>().Database.MigrateAsync();

        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        if (!includeDemoUsers)
            return;

        var userManager = sp.GetRequiredService<UserManager<User>>();
        await EnsureUserAsync(userManager, "admin@learnjwt.local", "Admin@12345", "Demo Admin", Roles.Admin);
        await EnsureUserAsync(userManager, "user@learnjwt.local", "User@12345", "Demo User", Roles.User);
    }

    private static async Task EnsureUserAsync(
        UserManager<User> userManager, string email, string password, string fullName, string role)
    {
        if (await userManager.FindByEmailAsync(email) is not null)
            return;

        var user = new User
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Seeding {email} failed: {string.Join(" ", result.Errors.Select(e => e.Description))}");

        await userManager.AddToRoleAsync(user, role);
    }
}
