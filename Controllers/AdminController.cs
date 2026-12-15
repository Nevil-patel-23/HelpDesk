using HelpDesk.Data;
using HelpDesk.Models;
using HelpDesk.Models.Enums;
using HelpDesk.Services.Interfaces;
using HelpDesk.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Controllers;

[Authorize(Roles = DbSeeder.RoleAdmin)]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ITicketService _ticketService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        ApplicationDbContext context,
        ITicketService ticketService,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ILogger<AdminController> logger)
    {
        _context = context;
        _ticketService = ticketService;
        _userManager = userManager;
        _roleManager = roleManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var totalTickets = await _context.Tickets.CountAsync();
        var openTickets = await _context.Tickets.CountAsync(t => t.Status == TicketStatus.Open);
        var inProgressTickets = await _context.Tickets.CountAsync(t => t.Status == TicketStatus.InProgress);
        var pendingTickets = await _context.Tickets.CountAsync(t => t.Status == TicketStatus.PendingResolution);
        var closedTickets = await _context.Tickets.CountAsync(t => t.Status == TicketStatus.Closed);
        var unassignedCount = await _context.Tickets.CountAsync(t => t.AssignedToUserId == null && t.Status != TicketStatus.Closed);

        // Calculate MTTR (Mean Time to Resolve) = ResolvedAt - CreatedAt
        var resolvedTickets = await _context.Tickets
            .Where(t => t.Status == TicketStatus.Closed && t.ResolvedAt != null)
            .Select(t => new { t.CreatedAt, ResolvedAt = t.ResolvedAt!.Value })
            .ToListAsync();

        var mttrFormatted = "N/A";
        if (resolvedTickets.Any())
        {
            var totalHours = resolvedTickets.Sum(t => (t.ResolvedAt - t.CreatedAt).TotalHours);
            var avgHours = totalHours / resolvedTickets.Count;
            mttrFormatted = avgHours < 24 ? $"{avgHours:F1} hours" : $"{avgHours / 24.0:F1} days";
        }

        // Status Distribution
        var statusDist = new Dictionary<string, int>
        {
            ["Open"] = openTickets,
            ["In Progress"] = inProgressTickets,
            ["Pending Resolution"] = pendingTickets,
            ["Closed"] = closedTickets
        };

        // Category Distribution
        var catCounts = await _context.Tickets
            .Include(t => t.Category)
            .GroupBy(t => t.Category.Name)
            .Select(g => new { Name = g.Key, Count = g.Count() })
            .ToListAsync();

        var categoryDist = catCounts.ToDictionary(k => k.Name, v => v.Count);

        // Priority Distribution
        var priorityCounts = await _context.Tickets
            .GroupBy(t => t.Priority)
            .Select(g => new { Priority = g.Key.ToString(), Count = g.Count() })
            .ToListAsync();

        var priorityDist = priorityCounts.ToDictionary(k => k.Priority, v => v.Count);

        // Recent Tickets (Top 5)
        var recentTickets = await _context.Tickets
            .Include(t => t.Category)
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .OrderByDescending(t => t.CreatedAt)
            .Take(5)
            .Select(t => new TicketItemViewModel
            {
                Id = t.Id,
                TicketNumber = t.TicketNumber,
                Title = t.Title,
                Status = t.Status,
                Priority = t.Priority,
                CategoryName = t.Category.Name,
                RequesterName = t.CreatedByUser.FullName,
                AssignedTechnicianName = t.AssignedToUser != null ? t.AssignedToUser.FullName : "Unassigned",
                CreatedAt = t.CreatedAt,
                HasUnread = t.TechHasUnread
            })
            .ToListAsync();

        var model = new AdminDashboardViewModel
        {
            TotalTickets = totalTickets,
            OpenTickets = openTickets,
            InProgressTickets = inProgressTickets,
            PendingResolutionTickets = pendingTickets,
            ClosedTickets = closedTickets,
            UnassignedTicketsCount = unassignedCount,
            MeanTimeToResolveFormatted = mttrFormatted,
            StatusDistribution = statusDist,
            CategoryDistribution = categoryDist,
            PriorityDistribution = priorityDist,
            RecentTickets = recentTickets
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> UnassignedQueue()
    {
        // Open tickets sorted by priority descending and then oldest first
        var unassignedTickets = await _context.Tickets
            .Include(t => t.Category)
            .Include(t => t.CreatedByUser)
            .Where(t => t.Status == TicketStatus.Open && t.AssignedToUserId == null)
            .OrderByDescending(t => t.Priority)
            .ThenBy(t => t.CreatedAt)
            .Select(t => new TicketItemViewModel
            {
                Id = t.Id,
                TicketNumber = t.TicketNumber,
                Title = t.Title,
                Status = t.Status,
                Priority = t.Priority,
                CategoryName = t.Category.Name,
                RequesterName = t.CreatedByUser.FullName,
                RequesterEmail = t.CreatedByUser.Email ?? string.Empty,
                CreatedAt = t.CreatedAt,
                HasUnread = t.TechHasUnread
            })
            .ToListAsync();

        var techUsers = await _userManager.GetUsersInRoleAsync(DbSeeder.RoleTechnician);
        var activeTechs = techUsers.Where(u => u.IsActive).ToList();

        // Count of currently assigned tickets that are not Closed
        var activeCounts = await _context.Tickets
            .Where(t => t.Status != TicketStatus.Closed && t.AssignedToUserId != null)
            .GroupBy(t => t.AssignedToUserId!)
            .Select(g => new { TechId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(k => k.TechId, v => v.Count);

        var techOptions = activeTechs.Select(t => new TechnicianOption
        {
            Id = t.Id,
            FullName = t.FullName,
            Email = t.Email ?? string.Empty,
            ActiveTicketCount = activeCounts.TryGetValue(t.Id, out var count) ? count : 0
        }).OrderBy(t => t.ActiveTicketCount).ToList();

        ViewBag.Technicians = techOptions;
        return View(unassignedTickets);
    }

    [HttpGet]
    public async Task<IActionResult> AllTickets(AllTicketsFilterViewModel filter)
    {
        var pageSize = filter.PageSize > 0 ? filter.PageSize : 15;
        var page = filter.CurrentPage > 0 ? filter.CurrentPage : 1;

        var query = _context.Tickets
            .Include(t => t.Category)
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchQuery))
        {
            var s = filter.SearchQuery.Trim().ToLower();
            query = query.Where(t => t.TicketNumber.ToLower().Contains(s) ||
                                     t.Title.ToLower().Contains(s) ||
                                     t.Description.ToLower().Contains(s) ||
                                     t.CreatedByUser.FullName.ToLower().Contains(s));
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(t => t.Status == filter.Status.Value);
        }

        if (filter.Priority.HasValue)
        {
            query = query.Where(t => t.Priority == filter.Priority.Value);
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(t => t.CategoryId == filter.CategoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.TechnicianId))
        {
            query = query.Where(t => t.AssignedToUserId == filter.TechnicianId);
        }

        if (filter.FromDate.HasValue)
        {
            var fromUtc = DateTime.SpecifyKind(filter.FromDate.Value.Date, DateTimeKind.Utc);
            query = query.Where(t => t.CreatedAt >= fromUtc);
        }

        if (filter.ToDate.HasValue)
        {
            var toUtc = DateTime.SpecifyKind(filter.ToDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            query = query.Where(t => t.CreatedAt <= toUtc);
        }

        query = query.OrderByDescending(t => t.Priority).ThenByDescending(t => t.CreatedAt);

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

        var tickets = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TicketItemViewModel
            {
                Id = t.Id,
                TicketNumber = t.TicketNumber,
                Title = t.Title,
                Status = t.Status,
                Priority = t.Priority,
                CategoryName = t.Category.Name,
                RequesterName = t.CreatedByUser.FullName,
                RequesterEmail = t.CreatedByUser.Email ?? string.Empty,
                AssignedTechnicianName = t.AssignedToUser != null ? t.AssignedToUser.FullName : "Unassigned",
                CreatedAt = t.CreatedAt,
                AutoCloseAt = t.AutoCloseAt,
                HasUnread = t.TechHasUnread
            })
            .ToListAsync();

        filter.Tickets = tickets;
        filter.CurrentPage = page;
        filter.TotalPages = totalPages == 0 ? 1 : totalPages;
        filter.TotalCount = totalCount;
        filter.PageSize = pageSize;

        // Populate options
        filter.CategoryOptions = await _context.Categories
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem { Value = c.Id.ToString(), Text = c.Name })
            .ToListAsync();

        var techUsers = await _userManager.GetUsersInRoleAsync(DbSeeder.RoleTechnician);
        filter.TechnicianOptions = techUsers.Where(u => u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new SelectListItem { Value = u.Id, Text = u.FullName })
            .ToList();

        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> TicketDetails(int id)
    {
        var ticket = await _context.Tickets
            .Include(t => t.Category)
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .Include(t => t.Attachments)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();

        // Clear TechHasUnread flag when admin inspects
        if (ticket.TechHasUnread)
        {
            ticket.TechHasUnread = false;
            await _context.SaveChangesAsync();
        }

        var model = new TicketDetailsViewModel
        {
            Id = ticket.Id,
            TicketNumber = ticket.TicketNumber,
            Title = ticket.Title,
            Description = ticket.Description,
            Status = ticket.Status,
            Priority = ticket.Priority,
            CategoryName = ticket.Category.Name,
            RequesterName = ticket.CreatedByUser.FullName,
            RequesterEmail = ticket.CreatedByUser.Email ?? string.Empty,
            AssignedTechnicianName = ticket.AssignedToUser?.FullName,
            AssignedTechnicianId = ticket.AssignedToUserId,
            ResolutionNotes = ticket.ResolutionNotes,
            CreatedAt = ticket.CreatedAt,
            ResolvedAt = ticket.ResolvedAt,
            AutoCloseAt = ticket.AutoCloseAt,
            CanConfirmOrReject = false,
            Attachments = ticket.Attachments.Select(a => new AttachmentItemViewModel
            {
                Id = a.Id,
                OriginalFileName = a.OriginalFileName,
                FileSizeFormatted = FormatBytes(a.FileSizeBytes),
                UploadedAt = a.UploadedAt
            }).ToList()
        };

        // Available technicians for assignment dialog
        var techUsers = await _userManager.GetUsersInRoleAsync(DbSeeder.RoleTechnician);
        var activeTechs = techUsers.Where(u => u.IsActive).ToList();

        var activeCounts = await _context.Tickets
            .Where(t => t.Status != TicketStatus.Closed && t.AssignedToUserId != null)
            .GroupBy(t => t.AssignedToUserId!)
            .Select(g => new { TechId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(k => k.TechId, v => v.Count);

        ViewBag.Technicians = activeTechs.Select(t => new TechnicianOption
        {
            Id = t.Id,
            FullName = t.FullName,
            Email = t.Email ?? string.Empty,
            ActiveTicketCount = activeCounts.TryGetValue(t.Id, out var count) ? count : 0
        }).OrderBy(t => t.ActiveTicketCount).ToList();

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(int ticketId, string technicianId, string? returnUrl = null)
    {
        var currentAdminId = _userManager.GetUserId(User)!;

        try
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            await _ticketService.AssignTicketAsync(ticketId, technicianId, currentAdminId, baseUrl);
            TempData["SuccessMessage"] = "Technician assignment updated successfully.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to assign ticket {TicketId}", ticketId);
            TempData["ErrorMessage"] = ex.Message;
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(TicketDetails), new { id = ticketId });
    }

   
[HttpGet]
public async Task<IActionResult> AuditTrail(int id)
{
    var ticket = await _context.Tickets
        .AsNoTracking()
        .Include(t => t.Logs)
            .ThenInclude(l => l.ChangedByUser)
        .FirstOrDefaultAsync(t => t.Id == id);

    if (ticket == null)
        return NotFound();

    var logs = ticket.Logs
        .OrderByDescending(l => l.Timestamp)
        .ToList();

    // Collect possible user IDs from assignment audit entries.
    var userIds = logs
        .Where(l =>
            l.Action == "Assigned" ||
            l.Action == "Reassigned")
        .SelectMany(l => new[] { l.OldValue, l.NewValue })
        .Where(value =>
            !string.IsNullOrWhiteSpace(value) &&
            Guid.TryParse(value, out _))
        .Distinct()
        .ToList();

    // Resolve existing GUIDs to user names.
    var users = await _context.Users
        .AsNoTracking()
        .Where(u => userIds.Contains(u.Id))
        .ToDictionaryAsync(
            u => u.Id,
            u => u.FullName ?? u.UserName ?? "Unknown user");

    string ResolveUserName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return value ?? string.Empty;

        return users.TryGetValue(value, out var name)
            ? name
            : value;
    }

    var model = new TicketAuditViewModel
    {
        TicketId = ticket.Id,
        TicketNumber = ticket.TicketNumber,
        Title = ticket.Title,

        Logs = logs.Select(l =>
        {
            var isAssignment =
                l.Action == "Assigned" ||
                l.Action == "Reassigned";

            return new AuditLogItemViewModel
            {
                Id = l.Id,
                Action = l.Action,

                OldValue = isAssignment
                    ? ResolveUserName(l.OldValue)
                    : l.OldValue,

                NewValue = isAssignment
                    ? ResolveUserName(l.NewValue)
                    : l.NewValue,

                ChangedByName =
                    l.ChangedByUser?.FullName ?? "System",

                ChangedByEmail =
                    l.ChangedByUser?.Email ?? string.Empty,

                Timestamp = l.Timestamp
            };
        }).ToList()
    };

    return View(model);
}


    [HttpGet]
    public async Task<IActionResult> Management(string tab = "users")
    {
        var users = await _context.Users
            .Where(u => u.Email != DbSeeder.SystemUserEmail)
            .OrderBy(u => u.FullName)
            .ToListAsync();

        var userList = new List<UserManagementItemViewModel>();
        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            userList.Add(new UserManagementItemViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                Role = roles.FirstOrDefault() ?? "None",
                IsActive = u.IsActive,
                CreatedAt = u.CreatedAt
            });
        }

        var categories = await _context.Categories
            .Include(c => c.Tickets)
            .OrderBy(c => c.Name)
            .Select(c => new CategoryManagementItemViewModel
            {
                Id = c.Id,
                Name = c.Name,
                IsActive = c.IsActive,
                TicketCount = c.Tickets.Count
            })
            .ToListAsync();

        var model = new AdminManagementViewModel
        {
            ActiveTab = tab,
            Users = userList,
            Categories = categories
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(CreateUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Validation failed: " + string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Management), new { tab = "users" });
        }

        var existing = await _userManager.FindByEmailAsync(model.Email);
        if (existing != null)
        {
            TempData["ErrorMessage"] = $"User with email '{model.Email}' already exists.";
            return RedirectToAction(nameof(Management), new { tab = "users" });
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            IsActive = true,
            EmailConfirmed = true,
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = "Failed to create user: " + string.Join(", ", result.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Management), new { tab = "users" });
        }

        if (await _roleManager.RoleExistsAsync(model.Role))
        {
            await _userManager.AddToRoleAsync(user, model.Role);
        }

        TempData["SuccessMessage"] = $"User '{user.FullName}' ({model.Role}) created successfully.";
        return RedirectToAction(nameof(Management), new { tab = "users" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditUser(EditUserViewModel model)
    {
        var currentAdminId = _userManager.GetUserId(User)!;
        var user = await _userManager.FindByIdAsync(model.Id);
        if (user == null) return NotFound();

        // Prevent admin deactivating self
        if (user.Id == currentAdminId && !model.IsActive)
        {
            TempData["ErrorMessage"] = "You cannot deactivate your own administrative account.";
            return RedirectToAction(nameof(Management), new { tab = "users" });
        }

        // Prevent deactivating the last active Admin
        if (await _userManager.IsInRoleAsync(user, DbSeeder.RoleAdmin) && !model.IsActive)
        {
            var adminUsers = await _userManager.GetUsersInRoleAsync(DbSeeder.RoleAdmin);
            var activeAdminCount = adminUsers.Count(a => a.IsActive && a.Id != user.Id);
            if (activeAdminCount == 0)
            {
                TempData["ErrorMessage"] = "Cannot deactivate the last remaining active Administrator.";
                return RedirectToAction(nameof(Management), new { tab = "users" });
            }
        }

        user.FullName = model.FullName.Trim();
        user.Email = model.Email.Trim();
        user.UserName = model.Email.Trim();
        user.IsActive = model.IsActive;

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            TempData["ErrorMessage"] = "Failed to update user: " + string.Join(", ", updateResult.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Management), new { tab = "users" });
        }

        // Update role if changed
        var currentRoles = await _userManager.GetRolesAsync(user);
        if (!currentRoles.Contains(model.Role))
        {
            await _userManager.RemoveFromRolesAsync(user, currentRoles);
            await _userManager.AddToRoleAsync(user, model.Role);
        }

        // Reset password if provided
        if (!string.IsNullOrWhiteSpace(model.NewPassword))
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetResult = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);
            if (!resetResult.Succeeded)
            {
                TempData["ErrorMessage"] = "User updated, but password reset failed: " + string.Join(", ", resetResult.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(Management), new { tab = "users" });
            }
        }

        TempData["SuccessMessage"] = $"Account '{user.FullName}' updated successfully.";
        return RedirectToAction(nameof(Management), new { tab = "users" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCategory(CategoryFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Name))
        {
            TempData["ErrorMessage"] = "Category name cannot be empty.";
            return RedirectToAction(nameof(Management), new { tab = "categories" });
        }

        var trimmed = model.Name.Trim();
        var exists = await _context.Categories.AnyAsync(c => c.Name.ToLower() == trimmed.ToLower());
        if (exists)
        {
            TempData["ErrorMessage"] = $"A category named '{trimmed}' already exists (case-insensitive).";
            return RedirectToAction(nameof(Management), new { tab = "categories" });
        }

        var cat = new Category
        {
            Name = trimmed,
            IsActive = true
        };

        _context.Categories.Add(cat);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Category '{cat.Name}' created successfully.";
        return RedirectToAction(nameof(Management), new { tab = "categories" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCategory(CategoryFormViewModel model)
    {
        var category = await _context.Categories.FindAsync(model.Id);
        if (category == null) return NotFound();

        var trimmed = model.Name.Trim();
        var exists = await _context.Categories.AnyAsync(c => c.Id != model.Id && c.Name.ToLower() == trimmed.ToLower());
        if (exists)
        {
            TempData["ErrorMessage"] = $"Another category named '{trimmed}' already exists.";
            return RedirectToAction(nameof(Management), new { tab = "categories" });
        }

        category.Name = trimmed;
        category.IsActive = model.IsActive;

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Category '{category.Name}' updated successfully.";
        return RedirectToAction(nameof(Management), new { tab = "categories" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleCategory(int id)
    {
        var category = await _context.Categories.FindAsync(id);
        if (category == null) return NotFound();

        category.IsActive = !category.IsActive;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Category '{category.Name}' is now {(category.IsActive ? "Active" : "Deactivated")}.";
        return RedirectToAction(nameof(Management), new { tab = "categories" });
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F2} MB";
    }
}
