using HelpDesk.Data;
using HelpDesk.Models;
using HelpDesk.Models.Enums;
using HelpDesk.Services.Interfaces;
using HelpDesk.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Controllers;

[Authorize(Roles = DbSeeder.RoleTechnician)]
public class WorkstationController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ITicketService _ticketService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<WorkstationController> _logger;

    public WorkstationController(
        ApplicationDbContext context,
        ITicketService ticketService,
        UserManager<ApplicationUser> userManager,
        ILogger<WorkstationController> logger)
    {
        _context = context;
        _ticketService = ticketService;
        _userManager = userManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string tab = "active", string? search = null, int page = 1)
    {
        var currentUserId = _userManager.GetUserId(User)!;
        var pageSize = 10;
        if (page < 1) page = 1;

        // Personal Metrics
        var activeCount = await _context.Tickets.CountAsync(t => t.AssignedToUserId == currentUserId && t.Status != TicketStatus.Closed);
        var resolvedList = await _context.Tickets
            .Where(t => t.AssignedToUserId == currentUserId && t.Status == TicketStatus.Closed && t.ResolvedAt != null)
            .Select(t => new { t.CreatedAt, ResolvedAt = t.ResolvedAt!.Value })
            .ToListAsync();

        var resolvedCount = resolvedList.Count;
        var avgHoursStr = "N/A";
        if (resolvedCount > 0)
        {
            var totalHours = resolvedList.Sum(t => (t.ResolvedAt - t.CreatedAt).TotalHours);
            var avgHours = totalHours / resolvedCount;
            avgHoursStr = avgHours < 24 ? $"{avgHours:F1} hours" : $"{avgHours / 24.0:F1} days";
        }

        var query = _context.Tickets
            .Include(t => t.Category)
            .Include(t => t.CreatedByUser)
            .Where(t => t.AssignedToUserId == currentUserId);

        if (tab.Equals("closed", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(t => t.Status == TicketStatus.Closed);
        }
        else
        {
            query = query.Where(t => t.Status != TicketStatus.Closed);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(t => t.TicketNumber.ToLower().Contains(s) ||
                                     t.Title.ToLower().Contains(s) ||
                                     t.Description.ToLower().Contains(s) ||
                                     t.CreatedByUser.FullName.ToLower().Contains(s));
        }

        // Urgent-first sorting
        query = query.OrderByDescending(t => t.Priority)
                     .ThenByDescending(t => t.CreatedAt);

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
                CreatedAt = t.CreatedAt,
                AutoCloseAt = t.AutoCloseAt,
                HasUnread = t.TechHasUnread
            })
            .ToListAsync();

        var model = new WorkstationViewModel
        {
            ActiveAssignedCount = activeCount,
            ResolvedTicketsCount = resolvedCount,
            AvgResolutionTimeFormatted = avgHoursStr,
            Tickets = tickets,
            ActiveTab = tab,
            SearchQuery = search,
            CurrentPage = page,
            TotalPages = totalPages == 0 ? 1 : totalPages,
            TotalCount = totalCount,
            PageSize = pageSize
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var currentUserId = _userManager.GetUserId(User)!;

        var ticket = await _context.Tickets
            .Include(t => t.Category)
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .Include(t => t.Attachments)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();

        // Enforce technician assignment check
        if (ticket.AssignedToUserId != currentUserId)
        {
            return Forbid();
        }

        // Clear TechHasUnread flag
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
            TechHasUnread = false,
            CanConfirmOrReject = false, // Tech cannot confirm or reject fixes
            Attachments = ticket.Attachments.Select(a => new AttachmentItemViewModel
            {
                Id = a.Id,
                OriginalFileName = a.OriginalFileName,
                FileSizeFormatted = FormatBytes(a.FileSizeBytes),
                UploadedAt = a.UploadedAt
            }).ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitResolution(SubmitResolutionViewModel model)
    {
        var currentUserId = _userManager.GetUserId(User)!;

        if (string.IsNullOrWhiteSpace(model.ResolutionNotes))
        {
            TempData["ErrorMessage"] = "Step-by-step resolution instructions are required.";
            return RedirectToAction(nameof(Details), new { id = model.TicketId });
        }

        try
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            await _ticketService.SubmitResolutionAsync(model.TicketId, model.ResolutionNotes, currentUserId, baseUrl);
            TempData["SuccessMessage"] = "Resolution instructions have been submitted to the requester. Ticket is now Pending Resolution.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to submit resolution for ticket {TicketId}", model.TicketId);
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = model.TicketId });
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F2} MB";
    }
}
