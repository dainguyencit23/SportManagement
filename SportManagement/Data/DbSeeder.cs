using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SportManagement.Models;

namespace SportManagement.Data;

// Seeds the database at startup in three steps, each safe to run on every start:
//   1. Required data the app cannot work without: roles, time slots, provinces/wards and the admin account.
//   2. Sample data for development and demos (users, sport centers, fields, services, bookings, payments, ...).
// Configuration (appsettings or user-secrets):
//   Seed:Admin:Email / Password / Name     admin account created when no admin exists
//   Seed:SampleData:Enabled                default: true in Development, false elsewhere
//   Seed:SampleData:Password               password of every sample account (default Password@123)
//   Seed:TimeSlots:FirstHour / LastHour / SlotMinutes
public static partial class DbSeeder
{
    private const string AdminRole = "Admin";
    private const string OwnerRole = "Owner";
    private const string PlayerRole = "Player";
    private static readonly string[] RequiredRoles = { AdminRole, OwnerRole, PlayerRole };
    private static readonly PasswordHasher<Users> Hasher = new();

    public static async Task SeedAsync(AppDbContext context, IConfiguration configuration, IHostEnvironment environment, ILogger logger)
    {
        await SeedRolesAsync(context, logger);
        await SeedTimeSlotsAsync(context, configuration, logger);
        await SeedAdministrativeUnitsAsync(context, logger);

        var sampleDataEnabled = configuration.GetValue("Seed:SampleData:Enabled", environment.IsDevelopment());
        var samplePassword = configuration["Seed:SampleData:Password"];
        if (string.IsNullOrWhiteSpace(samplePassword))
            samplePassword = DefaultSamplePassword;

        await SeedAdminAsync(context, configuration, logger, sampleDataEnabled ? samplePassword : null);

        if (sampleDataEnabled)
            await SeedSampleDataAsync(context, samplePassword, logger);
    }

    private static async Task SeedRolesAsync(AppDbContext context, ILogger logger)
    {
        var existing = await context.Roles.Select(role => role.RoleName).ToListAsync();
        var missing = RequiredRoles
            .Where(name => !existing.Contains(name, StringComparer.OrdinalIgnoreCase))
            .ToList();
        if (missing.Count == 0)
            return;

        context.Roles.AddRange(missing.Select(name => new Roles { RoleName = name }));
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded roles: {Roles}.", string.Join(", ", missing));
    }

    private static async Task SeedTimeSlotsAsync(AppDbContext context, IConfiguration configuration, ILogger logger)
    {
        if (await context.TimeSlots.AnyAsync())
            return;

        var firstHour = configuration.GetValue("Seed:TimeSlots:FirstHour", 6);
        var lastHour = configuration.GetValue("Seed:TimeSlots:LastHour", 22);
        var minutes = configuration.GetValue("Seed:TimeSlots:SlotMinutes", 60);
        if (firstHour < 0 || lastHour > 24 || firstHour >= lastHour || minutes <= 0 || 60 % minutes != 0)
        {
            logger.LogWarning("Seed:TimeSlots settings are invalid; no time slots were created.");
            return;
        }

        var slots = new List<TimeSlots>();
        for (var start = TimeSpan.FromHours(firstHour); start < TimeSpan.FromHours(lastHour); start += TimeSpan.FromMinutes(minutes))
        {
            var end = start + TimeSpan.FromMinutes(minutes);
            slots.Add(new TimeSlots
            {
                StartTime = TimeOnly.FromTimeSpan(start),
                EndTime = end >= TimeSpan.FromHours(24) ? new TimeOnly(23, 59, 59) : TimeOnly.FromTimeSpan(end)
            });
        }

        context.TimeSlots.AddRange(slots);
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} time slots from {First}:00 to {Last}:00.", slots.Count, firstHour, lastHour);
    }

    // The admin account comes from Seed:Admin:*. Without that configuration, sample mode creates
    // admin@example.com with the sample password so a fresh development database is usable at once.
    private static async Task SeedAdminAsync(AppDbContext context, IConfiguration configuration, ILogger logger, string? samplePassword)
    {
        var adminRole = await context.Roles.FirstOrDefaultAsync(role => role.RoleName == AdminRole);
        if (adminRole == null)
            return;
        if (await context.UserRoles.AnyAsync(userRole => userRole.RoleId == adminRole.Id))
            return;

        var email = configuration["Seed:Admin:Email"]?.Trim().ToLowerInvariant();
        var password = configuration["Seed:Admin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            if (samplePassword == null)
            {
                logger.LogWarning("No admin account exists. Set Seed:Admin:Email and Seed:Admin:Password (for example with dotnet user-secrets) and restart.");
                return;
            }
            email = SampleAdminEmail;
            password = samplePassword;
        }

        if (await context.Users.AnyAsync(user => user.Email == email))
        {
            logger.LogWarning("Seed admin email {Email} already belongs to another account; no admin was created.", email);
            return;
        }

        var admin = NewUser(configuration["Seed:Admin:Name"] ?? "Quản trị viên", email, null, password, UserStatus.Active, DateTime.UtcNow);
        context.Users.Add(admin);
        context.UserRoles.Add(new UserRoles { UserId = admin.Id, RoleId = adminRole.Id });
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded the admin account {Email}.", email);
    }

    private static Users NewUser(string name, string email, string? phone, string password, UserStatus status, DateTime createdAt)
    {
        var user = new Users
        {
            Name = name,
            Email = email,
            PhoneNumber = phone,
            Status = status,
            CreatedAt = createdAt,
            ResetCodeAttempts = 0
        };
        user.PasswordHash = Hasher.HashPassword(user, password);
        return user;
    }
}
