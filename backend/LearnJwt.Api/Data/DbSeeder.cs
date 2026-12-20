using LearnJwt.Api.Auth;
using LearnJwt.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LearnJwt.Api.Data;

public static class DbSeeder
{
    /// <summary>Applies migrations, creates the roles and, in Development, two demo tenants.</summary>
    public static async Task SeedAsync(IServiceProvider services, bool includeDemoData)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();

        await db.Database.MigrateAsync();

        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        if (!includeDemoData)
            return;

        var userManager = sp.GetRequiredService<UserManager<User>>();

        var acme = await EnsureTenantAsync(db, "Acme Corp");
        await EnsureUserAsync(userManager, acme, "admin@learnjwt.local", "Admin@12345", "Acme Admin", Roles.Admin);
        await EnsureUserAsync(userManager, acme, "user@learnjwt.local", "User@12345", "Acme User", Roles.User);
        await EnsureNotesAsync(db, acme, "Acme: Q1 roadmap", "Acme: Supplier list");

        var globex = await EnsureTenantAsync(db, "Globex Inc");
        await EnsureUserAsync(userManager, globex, "admin@globex.local", "Admin@12345", "Globex Admin", Roles.Admin);
        await EnsureNotesAsync(db, globex, "Globex: Secret project");
    }

    private static async Task<Tenant> EnsureTenantAsync(AppDbContext db, string name)
    {
        var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Name == name);
        if (tenant is not null)
            return tenant;

        tenant = new Tenant { Id = Guid.NewGuid(), Name = name, IsActive = true, CreatedAt = DateTime.UtcNow };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        return tenant;
    }

    private static async Task EnsureUserAsync(
        UserManager<User> userManager, Tenant tenant, string email, string password, string fullName, string role)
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
            CreatedAt = DateTime.UtcNow,
            TenantId = tenant.Id
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Seeding {email} failed: {string.Join(" ", result.Errors.Select(e => e.Description))}");

        await userManager.AddToRoleAsync(user, role);
    }

    /// <summary>No request, so no tenant: bypass the filter and set TenantId explicitly.</summary>
    private static async Task EnsureNotesAsync(AppDbContext db, Tenant tenant, params string[] titles)
    {
        if (await db.Notes.IgnoreQueryFilters().AnyAsync(n => n.TenantId == tenant.Id))
            return;

        foreach (var title in titles)
        {
            db.Notes.Add(new Note
            {
                Id = Guid.NewGuid(),
                TenantId = tenant.Id,
                Title = title,
                Body = $"Only {tenant.Name} members can see this.",
                CreatedByName = "Seeder",
                CreatedAt = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync();
    }
}
