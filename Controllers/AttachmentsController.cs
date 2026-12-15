using HelpDesk.Data;
using HelpDesk.Models;
using HelpDesk.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Controllers;

[Authorize]
[Route("[controller]")]
public class AttachmentsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IFileStorageService _fileStorage;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<AttachmentsController> _logger;

    public AttachmentsController(
        ApplicationDbContext context,
        IFileStorageService fileStorage,
        UserManager<ApplicationUser> userManager,
        ILogger<AttachmentsController> logger)
    {
        _context = context;
        _fileStorage = fileStorage;
        _userManager = userManager;
        _logger = logger;
    }

    [HttpGet("Download/{id:int}")]
    public async Task<IActionResult> Download(int id)
    {
        var currentUserId = _userManager.GetUserId(User);
        if (currentUserId == null) return Unauthorized();

        var attachment = await _context.Attachments
            .Include(a => a.Ticket)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (attachment == null || attachment.Ticket == null)
        {
            return NotFound("Attachment not found.");
        }

        var isAdmin = User.IsInRole(DbSeeder.RoleAdmin);
        var isTechnician = User.IsInRole(DbSeeder.RoleTechnician);
        var isEndUser = User.IsInRole(DbSeeder.RoleEndUser);

        // Security check against IDOR
        if (!isAdmin)
        {
            if (isTechnician && attachment.Ticket.AssignedToUserId != currentUserId)
            {
                _logger.LogWarning("Unauthorized attachment download attempt by Tech {UserId} for attachment {AttachmentId}", currentUserId, id);
                return Forbid();
            }
            if (isEndUser && attachment.Ticket.CreatedByUserId != currentUserId)
            {
                _logger.LogWarning("Unauthorized attachment download attempt by EndUser {UserId} for attachment {AttachmentId}", currentUserId, id);
                return Forbid();
            }
        }

        var (exists, stream, contentType, fileName) = _fileStorage.GetFile(attachment.FilePath, attachment.OriginalFileName);
        if (!exists || stream == null)
        {
            return NotFound("The file requested does not exist on disk.");
        }

        return File(stream, contentType, fileName);
    }
}
