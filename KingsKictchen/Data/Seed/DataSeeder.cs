using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Data.Seed;

public static class DataSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var config = services.GetRequiredService<IConfiguration>();
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger("DataSeeder");

        try
        {
            await SeedAdminAsync(db, config, log);
            // Categories and products are added in the catalog phase.
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Seeding skipped. Has Update-Database been run yet?");
        }
    }

    private static async Task SeedAdminAsync(AppDbContext db, IConfiguration config, ILogger log)
    {
        var email = config["Seed:AdminEmail"]?.Trim().ToLowerInvariant();
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        if (await db.Users.AnyAsync(u => u.Email == email)) return;

        db.Users.Add(new User
        {
            Email = email,
            FullName = config["Seed:AdminName"] ?? "King's Kitchen Admin",
            PasswordHash = PasswordHasher.Hash(password),
            Role = Roles.Admin,
        });
        await db.SaveChangesAsync();
        log.LogInformation("Seeded admin user {Email}", email);
    }
}