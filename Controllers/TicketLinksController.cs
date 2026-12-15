using HelpDesk.Data;
using HelpDesk.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Controllers;

[Authorize]
[Route("[controller]")]
public class TicketLinksController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<TicketLinksController> _logger;

    public TicketLinksController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        ILogger<TicketLinksController> logger)
    {
        _context = context;
        _userManager = userManager;
        _logger = logger;
    }

    [HttpGet("Details/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var currentUserId = _userManager.GetUserId(User);
        if (currentUserId == null)
        {
            return Challenge();
        }

        var ticket = await _context.Tickets.FirstOrDefaultAsync(t => t.Id == id);
        if (ticket == null)
        {
            return NotFound();
        }

        // 1. Admin can access any ticket -> route to Admin ticket inspector
        if (User.IsInRole(DbSeeder.RoleAdmin))
        {
            return RedirectToAction("TicketDetails", "Admin", new { id = ticket.Id });
        }

        // 2. Technician can only access tickets assigned to them -> route to Workstation
        if (User.IsInRole(DbSeeder.RoleTechnician))
        {
            if (ticket.AssignedToUserId == currentUserId)
            {
                return RedirectToAction("Details", "Workstation", new { id = ticket.Id });
            }

            _logger.LogWarning("Technician {UserId} attempted unauthorized access to ticket {TicketId}", currentUserId, id);
            return Forbid();
        }

        // 3. EndUser can only access tickets created by them -> route to My Tickets details
        if (User.IsInRole(DbSeeder.RoleEndUser))
        {
            if (ticket.CreatedByUserId == currentUserId)
            {
                return RedirectToAction("Details", "Tickets", new { id = ticket.Id });
            }

            _logger.LogWarning("EndUser {UserId} attempted unauthorized access to ticket {TicketId}", currentUserId, id);
            return Forbid();
        }

        return Forbid();
    }
}
