using HelpDesk.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Data;

public static class DbSeeder
{
    public const string RoleAdmin = "Admin";
    public const string RoleTechnician = "Technician";
    public const string RoleEndUser = "EndUser";

    public const string SystemUserEmail = "system@helpdesk.local";

    public static async Task SeedAsync(IServiceProvider serviceProvider, IConfiguration configuration, ILogger logger)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        // 1. Seed Roles
        string[] roles = [RoleAdmin, RoleTechnician, RoleEndUser];
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var roleResult = await roleManager.CreateAsync(new IdentityRole(role));
                if (roleResult.Succeeded)
                {
                    logger.LogInformation("Role '{Role}' created successfully.", role);
                }
                else
                {
                    logger.LogError("Failed to create role '{Role}': {Errors}", role, string.Join(", ", roleResult.Errors.Select(e => e.Description)));
                }
            }
        }

        // 2. Seed Initial Categories
        string[] initialCategories = ["Hardware", "Software", "Network", "Access and Accounts", "Other"];
        foreach (var catName in initialCategories)
        {
            var exists = await context.Categories.AnyAsync(c => c.Name.ToLower() == catName.ToLower());
            if (!exists)
            {
                context.Categories.Add(new Category
                {
                    Name = catName,
                    IsActive = true
                });
            }
        }
        await context.SaveChangesAsync();

        // 3. Seed System User (for background audit logs - CANNOT log in)
        var systemUser = await userManager.FindByEmailAsync(SystemUserEmail);
        if (systemUser == null)
        {
            systemUser = new ApplicationUser
            {
                UserName = SystemUserEmail,
                Email = SystemUserEmail,
                FullName = "HelpDesk Automated System",
                IsActive = false, // Inactive: blocked from sign in
                EmailConfirmed = true,
                LockoutEnabled = true,
                LockoutEnd = DateTimeOffset.MaxValue,
                CreatedAt = DateTime.UtcNow
            };

            // Non-usable secure random password
            var dummyPassword = $"Sys_{Guid.NewGuid():N}!Aa198";
            var result = await userManager.CreateAsync(systemUser, dummyPassword);
            if (result.Succeeded)
            {
                logger.LogInformation("System audit account created successfully.");
            }
            else
            {
                logger.LogError("Failed to create System audit account: {Errors}", string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }

        // 4. Seed First Admin Account
        var adminEmail = configuration["SeedData:AdminEmail"] ?? "admin@helpdesk.local";
        var adminPassword = configuration["SeedData:AdminPassword"] ?? "Admin@HelpDesk2026!";
        var adminFullName = configuration["SeedData:AdminFullName"] ?? "Enterprise Administrator";

        var adminUser = await userManager.FindByEmailAsync(adminEmail);
        if (adminUser == null)
        {
            adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = adminFullName,
                IsActive = true,
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow
            };

            var createAdmin = await userManager.CreateAsync(adminUser, adminPassword);
            if (createAdmin.Succeeded)
            {
                await userManager.AddToRoleAsync(adminUser, RoleAdmin);
                logger.LogInformation("Initial Admin account '{Email}' created successfully.", adminEmail);
            }
            else
            {
                logger.LogError("Failed to create Admin account: {Errors}", string.Join(", ", createAdmin.Errors.Select(e => e.Description)));
            }
        }
        else
        {
            if (!await userManager.IsInRoleAsync(adminUser, RoleAdmin))
            {
                await userManager.AddToRoleAsync(adminUser, RoleAdmin);
            }
        }

        // 5. Seed Sample Technician Account (Development)
        var techEmail = configuration["SeedData:TechEmail"] ?? "tech@helpdesk.local";
        var techPassword = configuration["SeedData:TechPassword"] ?? "Tech@HelpDesk2026!";
        var techFullName = configuration["SeedData:TechFullName"] ?? "Alex Rivers (Technician)";

        var techUser = await userManager.FindByEmailAsync(techEmail);
        if (techUser == null)
        {
            techUser = new ApplicationUser
            {
                UserName = techEmail,
                Email = techEmail,
                FullName = techFullName,
                IsActive = true,
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow
            };

            var createTech = await userManager.CreateAsync(techUser, techPassword);
            if (createTech.Succeeded)
            {
                await userManager.AddToRoleAsync(techUser, RoleTechnician);
                logger.LogInformation("Sample Technician account '{Email}' created successfully.", techEmail);
            }
            else
            {
                logger.LogError("Failed to create Technician account: {Errors}", string.Join(", ", createTech.Errors.Select(e => e.Description)));
            }
        }
        else
        {
            if (!await userManager.IsInRoleAsync(techUser, RoleTechnician))
            {
                await userManager.AddToRoleAsync(techUser, RoleTechnician);
            }
        }

        // 6. Seed Sample EndUser Account (Development)
        var userEmail = configuration["SeedData:UserEmail"] ?? "user@helpdesk.local";
        var userPassword = configuration["SeedData:UserPassword"] ?? "User@HelpDesk2026!";
        var userFullName = configuration["SeedData:UserFullName"] ?? "Sarah Jenkins (Employee)";

        var endUser = await userManager.FindByEmailAsync(userEmail);
        if (endUser == null)
        {
            endUser = new ApplicationUser
            {
                UserName = userEmail,
                Email = userEmail,
                FullName = userFullName,
                IsActive = true,
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow
            };

            var createUser = await userManager.CreateAsync(endUser, userPassword);
            if (createUser.Succeeded)
            {
                await userManager.AddToRoleAsync(endUser, RoleEndUser);
                logger.LogInformation("Sample EndUser account '{Email}' created successfully.", userEmail);
            }
            else
            {
                logger.LogError("Failed to create EndUser account: {Errors}", string.Join(", ", createUser.Errors.Select(e => e.Description)));
            }
        }
        else
        {
            if (!await userManager.IsInRoleAsync(endUser, RoleEndUser))
            {
                await userManager.AddToRoleAsync(endUser, RoleEndUser);
            }
        }
    }
}
