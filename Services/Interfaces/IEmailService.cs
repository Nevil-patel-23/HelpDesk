using HelpDesk.Models;

namespace HelpDesk.Services.Interfaces;

public interface IEmailService
{
    Task<bool> SendResolutionSubmittedEmailAsync(Ticket ticket, ApplicationUser endUser, ApplicationUser? technician, string ticketUrl);
    Task<bool> SendUrgentTicketCreatedEmailAsync(Ticket ticket, IEnumerable<ApplicationUser> admins, string ticketUrl);
    Task<bool> SendUrgentTicketAssignedEmailAsync(Ticket ticket, ApplicationUser technician, string ticketUrl, bool isReassigned);
    Task<bool> SendAutoCloseReminderEmailAsync(Ticket ticket, ApplicationUser endUser, string ticketUrl);
}
