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
using HelpDesk.Services;
using System.IO;

namespace HelpDesk.Controllers;

[Authorize(Roles = DbSeeder.RoleEndUser)]
public class TicketsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ITicketService _ticketService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<TicketsController> _logger;

    public TicketsController(
        ApplicationDbContext context,
        ITicketService ticketService,
        UserManager<ApplicationUser> userManager,
        ILogger<TicketsController> logger)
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

        
var userTickets = _context.Tickets
    .AsNoTracking()
    .Where(t => t.CreatedByUserId == currentUserId);

ViewBag.TotalTickets = await userTickets.CountAsync();

ViewBag.ActiveTickets = await userTickets
    .CountAsync(t => t.Status != TicketStatus.Closed);

ViewBag.InProgressTickets = await userTickets
    .CountAsync(t => t.Status == TicketStatus.InProgress);

ViewBag.ClosedTickets = await userTickets
    .CountAsync(t => t.Status == TicketStatus.Closed);


        var pageSize = 10;
        if (page < 1) page = 1;

        var query = _context.Tickets
            .Include(t => t.Category)
            .Include(t => t.AssignedToUser)
            .Where(t => t.CreatedByUserId == currentUserId);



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
                                     t.Description.ToLower().Contains(s));
        }

        // Sorting: Urgent-first, then by date descending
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
                AssignedTechnicianName = t.AssignedToUser != null ? t.AssignedToUser.FullName : "Unassigned",
                CreatedAt = t.CreatedAt,
                AutoCloseAt = t.AutoCloseAt,
                HasUnread = t.UserHasUnread
            })
            .ToListAsync();

        var model = new TicketListViewModel
        {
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
    public async Task<IActionResult> Create()
    {
        var categories = await _context.Categories
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem { Value = c.Id.ToString(), Text = c.Name })
            .ToListAsync();

        var model = new CreateTicketViewModel
        {
            CategoryOptions = categories
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateTicketViewModel model)
    {
        var currentUserId = _userManager.GetUserId(User)!;

        // Validate attachment count, size, and file type
var files = model.Attachments?
    .Where(f => f != null && f.Length > 0)
    .ToList() ?? new List<IFormFile>();

if (files.Count > FileStorageService.MaxAttachmentsPerTicket)
{
    ModelState.AddModelError(
        nameof(model.Attachments),
        "You can upload a maximum of 3 files per ticket.");
}

foreach (var file in files)
{
    if (!FileStorageService.IsAllowedExtensionName(file.FileName))
    {
        ModelState.AddModelError(
            nameof(model.Attachments),
            $"'{file.FileName}' has an unsupported file type. " +
            "Allowed formats: PNG, JPG, PDF, TXT, DOCX, XLSX.");
    }

    if (file.Length > FileStorageService.MaxFileSizeBytes)
    {
        ModelState.AddModelError(
            nameof(model.Attachments),
            $"'{file.FileName}' exceeds the 5 MB file size limit.");
    }
}

        if (!ModelState.IsValid)
        {
            model.CategoryOptions = await _context.Categories
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new SelectListItem { Value = c.Id.ToString(), Text = c.Name })
                .ToListAsync();

            return View(model);
        }

        try
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var createDto = new CreateTicketModel(
    model.Title,
    model.Description,
    model.Priority,
    model.CategoryId!.Value);

            var ticket = await _ticketService.CreateTicketAsync(createDto, currentUserId, model.Attachments, baseUrl);

            TempData["SuccessMessage"] = $"Ticket #{ticket.TicketNumber} has been successfully created.";
            return RedirectToAction(nameof(Details), new { id = ticket.Id });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create ticket.");
            ModelState.AddModelError(string.Empty, ex.Message);

            model.CategoryOptions = await _context.Categories
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new SelectListItem { Value = c.Id.ToString(), Text = c.Name })
                .ToListAsync();

            return View(model);
        }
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

        // Enforce ticket ownership
        if (ticket.CreatedByUserId != currentUserId)
        {
            return Forbid();
        }

        // Clear unread flag for user
        if (ticket.UserHasUnread)
        {
            ticket.UserHasUnread = false;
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
            UserHasUnread = false,
            CanConfirmOrReject = ticket.Status == TicketStatus.PendingResolution,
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
    public async Task<IActionResult> ConfirmFix(int id)
    {
        var currentUserId = _userManager.GetUserId(User)!;

        try
        {
            await _ticketService.ConfirmFixAsync(id, currentUserId);
            TempData["SuccessMessage"] = "Thank you! You have confirmed the fix and this ticket is now closed.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to confirm fix for ticket {TicketId}", id);
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectFix(int id, string feedback)
    {
        var currentUserId = _userManager.GetUserId(User)!;

        if (string.IsNullOrWhiteSpace(feedback))
        {
            TempData["ErrorMessage"] = "Please provide details explaining why the proposed resolution did not work.";
            return RedirectToAction(nameof(Details), new { id });
        }

        try
        {
            await _ticketService.RejectFixAsync(id, feedback, currentUserId);
            TempData["SuccessMessage"] = "The resolution was rejected. Your ticket has been reopened with the assigned technician.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reject fix for ticket {TicketId}", id);
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F2} MB";
    }
}
