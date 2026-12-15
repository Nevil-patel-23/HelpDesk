using HelpDesk.Data;
using HelpDesk.Models;
using HelpDesk.Models.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Controllers;

[Authorize]
[Route("[controller]")]
public class CommentsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<CommentsController> _logger;

    public CommentsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        ILogger<CommentsController> logger)
    {
        _context = context;
        _userManager = userManager;
        _logger = logger;
    }

    public record AddCommentDto(int TicketId, string Message, bool IsInternalNote);

    [HttpGet("GetComments/{ticketId:int}")]
    public async Task<IActionResult> GetComments(int ticketId)
    {
        var currentUserId = _userManager.GetUserId(User);
        if (currentUserId == null) return Unauthorized();

        var isAdmin = User.IsInRole(DbSeeder.RoleAdmin);
        var isTechnician = User.IsInRole(DbSeeder.RoleTechnician);
        var isEndUser = User.IsInRole(DbSeeder.RoleEndUser);

        var ticket = await _context.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId);
        if (ticket == null) return NotFound(new { error = "Ticket not found." });

        // Ownership/Role Authorization check
        if (!isAdmin)
        {
            if (isTechnician && ticket.AssignedToUserId != currentUserId)
            {
                return Forbid();
            }
            if (isEndUser && ticket.CreatedByUserId != currentUserId)
            {
                return Forbid();
            }
        }

        // Clear unread indicator for this user role
        var needsSave = false;
        if (isEndUser && ticket.UserHasUnread)
        {
            ticket.UserHasUnread = false;
            needsSave = true;
        }
        else if ((isAdmin || isTechnician) && ticket.TechHasUnread)
        {
            ticket.TechHasUnread = false;
            needsSave = true;
        }

        if (needsSave)
        {
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                // Ignore concurrency on unread flag clear
            }
        }

        // Query comments - EndUsers must NEVER see internal notes (database level filtering)
        var commentsQuery = _context.Comments
            .Include(c => c.User)
            .Where(c => c.TicketId == ticketId);

        if (isEndUser)
        {
            commentsQuery = commentsQuery.Where(c => !c.IsInternalNote);
        }

        var commentsList = await commentsQuery
            .OrderBy(c => c.CreatedAt)
            .ToListAsync();

        var result = commentsList.Select(c => new
        {
            id = c.Id,
            userId = c.UserId,
            userName = c.User?.FullName ?? "Unknown",
            userEmail = c.User?.Email ?? string.Empty,
            message = c.Message,
            isInternalNote = c.IsInternalNote,
            createdAtUtc = c.CreatedAt.ToString("o"),
            formattedTime = c.CreatedAt.ToLocalTime().ToString("MMM dd, yyyy h:mm tt"),
            isMine = c.UserId == currentUserId
        });

        return Json(new
        {
            ticketId = ticket.Id,
            isClosed = ticket.Status == TicketStatus.Closed,
            canPostInternalNotes = isAdmin || isTechnician,
            comments = result
        });
    }

    [HttpPost("AddComment")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment([FromBody] AddCommentDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Message))
        {
            return BadRequest(new { error = "Comment message cannot be empty." });
        }

        var currentUserId = _userManager.GetUserId(User);
        if (currentUserId == null) return Unauthorized();

        var currentUser = await _userManager.FindByIdAsync(currentUserId);
        if (currentUser == null || !currentUser.IsActive)
        {
            return Unauthorized(new { error = "Account is inactive or invalid." });
        }

        var isAdmin = User.IsInRole(DbSeeder.RoleAdmin);
        var isTechnician = User.IsInRole(DbSeeder.RoleTechnician);
        var isEndUser = User.IsInRole(DbSeeder.RoleEndUser);

        var ticket = await _context.Tickets.FirstOrDefaultAsync(t => t.Id == dto.TicketId);
        if (ticket == null) return NotFound(new { error = "Ticket not found." });

        // Access check
        if (!isAdmin)
        {
            if (isTechnician && ticket.AssignedToUserId != currentUserId)
            {
                return Forbid();
            }
            if (isEndUser && ticket.CreatedByUserId != currentUserId)
            {
                return Forbid();
            }
        }

        // Closed ticket check: strictly read-only after closure
        if (ticket.Status == TicketStatus.Closed)
        {
            return BadRequest(new { error = "This ticket is closed and cannot receive new comments." });
        }

        // EndUsers cannot post internal notes
        var isInternal = dto.IsInternalNote && (isAdmin || isTechnician);

        var comment = new Comment
        {
            TicketId = ticket.Id,
            UserId = currentUserId,
            Message = dto.Message.Trim(),
            IsInternalNote = isInternal,
            CreatedAt = DateTime.UtcNow
        };

        _context.Comments.Add(comment);

        // Update unread flags: internal notes do NOT set unread flags
        if (!isInternal)
        {
            if (isAdmin)
            {
                ticket.UserHasUnread = true;
                ticket.TechHasUnread = true;
            }
            else if (isTechnician)
            {
                ticket.UserHasUnread = true;
            }
            else if (isEndUser)
            {
                ticket.TechHasUnread = true;
            }
        }

        await _context.SaveChangesAsync();

        return Json(new
        {
            id = comment.Id,
            userId = comment.UserId,
            userName = currentUser.FullName,
            userEmail = currentUser.Email,
            message = comment.Message,
            isInternalNote = comment.IsInternalNote,
            createdAtUtc = comment.CreatedAt.ToString("o"),
            formattedTime = comment.CreatedAt.ToLocalTime().ToString("MMM dd, yyyy h:mm tt"),
            isMine = true
        });
    }
}
