using HelpDesk.Models;
using HelpDesk.Models.Enums;
using Microsoft.AspNetCore.Http;

namespace HelpDesk.Services.Interfaces;

public record CreateTicketModel(
    string Title,
    string Description,
    TicketPriority Priority,
    int CategoryId
);

public interface ITicketService
{
    Task<Ticket> CreateTicketAsync(CreateTicketModel model, string createdByUserId, IEnumerable<IFormFile>? attachments, string baseUrl);
    Task AssignTicketAsync(int ticketId, string technicianId, string adminUserId, string baseUrl);
    Task SubmitResolutionAsync(int ticketId, string resolutionNotes, string technicianId, string baseUrl);
    Task ConfirmFixAsync(int ticketId, string endUserId);
    Task RejectFixAsync(int ticketId, string feedbackMessage, string endUserId);
    Task<string> GenerateTicketNumberAsync();
}
