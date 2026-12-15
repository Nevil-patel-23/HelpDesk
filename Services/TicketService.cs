using HelpDesk.Data;
using HelpDesk.Models;
using HelpDesk.Models.Enums;
using HelpDesk.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
namespace HelpDesk.Services;

public class TicketService : ITicketService
{
    private readonly ApplicationDbContext _context;
    private readonly IFileStorageService _fileStorage;
    private readonly IEmailService _emailService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IOptions<BrevoSettings> _brevoSettings;
    private readonly ILogger<TicketService> _logger;

    public TicketService(
        ApplicationDbContext context,
        IFileStorageService fileStorage,
        IEmailService emailService,
        UserManager<ApplicationUser> userManager,
        IOptions<BrevoSettings> brevoSettings,
        ILogger<TicketService> logger)
    {
        _context = context;
        _fileStorage = fileStorage;
        _emailService = emailService;
        _userManager = userManager;
        _brevoSettings = brevoSettings;
        _logger = logger;
    }

    public async Task<string> GenerateTicketNumberAsync()
    {
        try
        {
            // Execute sequence query on PostgreSQL
            var sequenceVal = await _context.Database
                .SqlQueryRaw<long>("SELECT nextval('\"TicketNumberSequence\"') AS \"Value\"")
                .FirstAsync();

            return $"HD-{sequenceVal:D4}";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get sequence nextval, falling back to count-based generation.");
            var count = await _context.Tickets.CountAsync() + 1;
            return $"HD-{count:D4}";
        }
    }

    public async Task<Ticket> CreateTicketAsync(CreateTicketModel model, string createdByUserId, IEnumerable<IFormFile>? attachments, string baseUrl)
    {
        var category = await _context.Categories.FindAsync(model.CategoryId);
        if (category == null || !category.IsActive)
        {
            throw new InvalidOperationException("Selected category is invalid or inactive.");
        }

        var creator = await _userManager.FindByIdAsync(createdByUserId);
        if (creator == null || !creator.IsActive)
        {
            throw new InvalidOperationException("User account is inactive or not found.");
        }

        var ticketNumber = await GenerateTicketNumberAsync();

        var ticket = new Ticket
        {
            TicketNumber = ticketNumber,
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            Status = TicketStatus.Open,
            Priority = model.Priority,
            CategoryId = model.CategoryId,
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTime.UtcNow,
            TechHasUnread = true // Notify technician queue of new ticket
        };

        _context.Tickets.Add(ticket);
        await _context.SaveChangesAsync();

        // Audit Log: TicketCreated
        _context.TicketLogs.Add(new TicketLog
        {
            TicketId = ticket.Id,
            ChangedByUserId = createdByUserId,
            Action = "TicketCreated",
            NewValue = ticket.TicketNumber,
            Timestamp = DateTime.UtcNow
        });

        // Process attachments (max 3 files, allowed extension, max 5MB)
        if (attachments != null)
        {
            var files = attachments
                .Where(f => f != null && f.Length > 0)
                .ToList();

            if (files.Count > FileStorageService.MaxAttachmentsPerTicket)
            {
                throw new InvalidOperationException(
                    $"You can upload a maximum of {FileStorageService.MaxAttachmentsPerTicket} files per ticket.");
            }

            foreach (var file in files)
            {
                if (!_fileStorage.IsAllowedExtension(file.FileName))
                {
                    throw new InvalidOperationException(
                        $"'{file.FileName}' has an unsupported file type.");
                }

                if (!_fileStorage.IsAllowedSize(file.Length))
                {
                    throw new InvalidOperationException(
                        $"'{file.FileName}' is empty or exceeds the 5 MB file size limit.");
                }

                var saved = await _fileStorage.SaveFileAsync(file);

                _context.Attachments.Add(new Attachment
                {
                    TicketId = ticket.Id,
                    FilePath = saved.filePath,
                    OriginalFileName = saved.originalFileName,
                    FileSizeBytes = saved.fileSize,
                    ContentType = saved.contentType,
                    UploadedAt = DateTime.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync();

        // Send an email to active Admins only when an Urgent ticket is created
        if (ticket.Priority == TicketPriority.Urgent)
        {
            var adminUsers = await _userManager.GetUsersInRoleAsync(DbSeeder.RoleAdmin);

            var activeAdmins = adminUsers
                .Where(admin => admin.IsActive && !string.IsNullOrWhiteSpace(admin.Email))
                .ToList();

            // Ensure the email template can access the creator and category details
            ticket.CreatedByUser = creator;
            ticket.Category = category;

            var effectiveBaseUrl = !string.IsNullOrWhiteSpace(_brevoSettings.Value.AppBaseUrl)
                ? _brevoSettings.Value.AppBaseUrl
                : baseUrl;

            var ticketUrl = $"{effectiveBaseUrl.TrimEnd('/')}/TicketLinks/Details/{ticket.Id}";

            try
            {
                var emailSent = await _emailService.SendUrgentTicketCreatedEmailAsync(
                    ticket,
                    activeAdmins,
                    ticketUrl);

                if (!emailSent)
                {
                    _logger.LogWarning(
                        "Urgent ticket creation email was not sent for ticket {TicketNumber}",
                        ticket.TicketNumber);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to send urgent ticket creation email for ticket {TicketNumber}",
                    ticket.TicketNumber);
            }
        }

        return ticket;
    }

    public async Task AssignTicketAsync(int ticketId, string technicianId, string adminUserId, string baseUrl)
    {
        var ticket = await _context.Tickets
            .Include(t => t.CreatedByUser)
            .Include(t => t.Category)
            .FirstOrDefaultAsync(t => t.Id == ticketId);

        if (ticket == null)
        {
            throw new KeyNotFoundException($"Ticket {ticketId} not found.");
        }

        if (ticket.Status == TicketStatus.Closed)
        {
            throw new InvalidOperationException("Cannot assign a permanently closed ticket.");
        }

        var technician = await _userManager.FindByIdAsync(technicianId);
        if (technician == null || !technician.IsActive)
        {
            throw new InvalidOperationException("Technician account not found or inactive.");
        }

        var oldTechnicianId = ticket.AssignedToUserId;
        var isReassigned = !string.IsNullOrEmpty(oldTechnicianId) && oldTechnicianId != technicianId;

        ticket.AssignedToUserId = technicianId;

        // On initial assignment, change Open to InProgress
        var statusChanged = false;
        var oldStatus = ticket.Status;
        if (ticket.Status == TicketStatus.Open)
        {
            ticket.Status = TicketStatus.InProgress;
            statusChanged = true;
        }

        // Set TechHasUnread flag for technician
        ticket.TechHasUnread = true;

        // Log assignment
        _context.TicketLogs.Add(new TicketLog
        {
            TicketId = ticket.Id,
            ChangedByUserId = adminUserId,
            Action = isReassigned ? "Reassigned" : "Assigned",
            OldValue = oldTechnicianId,
            NewValue = technician.FullName,
            Timestamp = DateTime.UtcNow
        });

        if (statusChanged)
        {
            _context.TicketLogs.Add(new TicketLog
            {
                TicketId = ticket.Id,
                ChangedByUserId = adminUserId,
                Action = "StatusChanged",
                OldValue = oldStatus.ToString(),
                NewValue = ticket.Status.ToString(),
                Timestamp = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync();

        // Send an email only when an Urgent ticket is assigned or reassigned
        if (ticket.Priority == TicketPriority.Urgent)
        {
            var effectiveBaseUrl = !string.IsNullOrWhiteSpace(_brevoSettings.Value.AppBaseUrl)
                ? _brevoSettings.Value.AppBaseUrl
                : baseUrl;

            var ticketUrl = $"{effectiveBaseUrl.TrimEnd('/')}/TicketLinks/Details/{ticket.Id}";

            try
            {
                var emailSent = await _emailService.SendUrgentTicketAssignedEmailAsync(
                    ticket,
                    technician,
                    ticketUrl,
                    isReassigned);

                if (!emailSent)
                {
                    _logger.LogWarning(
                        "Urgent assignment email was not sent for ticket {TicketNumber}",
                        ticket.TicketNumber);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to send urgent assignment email for ticket {TicketNumber}",
                    ticket.TicketNumber);
            }
        }
    }

    public async Task SubmitResolutionAsync(int ticketId, string resolutionNotes, string technicianId, string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(resolutionNotes))
        {
            throw new ArgumentException("Resolution instructions cannot be empty.", nameof(resolutionNotes));
        }

        var ticket = await _context.Tickets
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .Include(t => t.Category)
            .FirstOrDefaultAsync(t => t.Id == ticketId);

        if (ticket == null)
        {
            throw new KeyNotFoundException($"Ticket {ticketId} not found.");
        }

        if (ticket.AssignedToUserId != technicianId)
        {
            throw new UnauthorizedAccessException("Only the assigned technician may submit resolution instructions.");
        }

        if (ticket.Status != TicketStatus.InProgress)
        {
            throw new InvalidOperationException("Resolution can only be submitted for tickets In Progress.");
        }

        var oldStatus = ticket.Status;

        ticket.Status = TicketStatus.PendingResolution;
        ticket.ResolutionNotes = resolutionNotes.Trim();
        ticket.AutoCloseAt = DateTime.UtcNow.AddMinutes(2); // Change AddHour(72)
        ticket.ReminderSentAt = null;
        ticket.UserHasUnread = true; // Alert EndUser

        // Audit Logs: ResolutionSubmitted & StatusChanged
        _context.TicketLogs.Add(new TicketLog
        {
            TicketId = ticket.Id,
            ChangedByUserId = technicianId,
            Action = "ResolutionSubmitted",
            NewValue = ticket.ResolutionNotes,
            Timestamp = DateTime.UtcNow
        });

        _context.TicketLogs.Add(new TicketLog
        {
            TicketId = ticket.Id,
            ChangedByUserId = technicianId,
            Action = "StatusChanged",
            OldValue = oldStatus.ToString(),
            NewValue = ticket.Status.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();

        // Send resolution instructions to the EndUser
        if (ticket.CreatedByUser != null && !string.IsNullOrWhiteSpace(ticket.CreatedByUser.Email))
        {
            var effectiveBaseUrl = !string.IsNullOrWhiteSpace(_brevoSettings.Value.AppBaseUrl)
                ? _brevoSettings.Value.AppBaseUrl
                : baseUrl;

            var ticketUrl = $"{effectiveBaseUrl.TrimEnd('/')}/TicketLinks/Details/{ticket.Id}";

            try
            {
                var emailSent = await _emailService.SendResolutionSubmittedEmailAsync(
                    ticket,
                    ticket.CreatedByUser,
                    ticket.AssignedToUser,
                    ticketUrl);

                if (!emailSent)
                {
                    _logger.LogWarning(
                        "Resolution email was not sent for ticket {TicketNumber}",
                        ticket.TicketNumber);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to send resolution email for ticket {TicketNumber}",
                    ticket.TicketNumber);
            }
        }
    }

    public async Task ConfirmFixAsync(int ticketId, string endUserId)
    {
        var ticket = await _context.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId);

        if (ticket == null)
        {
            throw new KeyNotFoundException($"Ticket {ticketId} not found.");
        }

        if (ticket.CreatedByUserId != endUserId)
        {
            throw new UnauthorizedAccessException("You can only confirm fixes for your own tickets.");
        }

        if (ticket.Status != TicketStatus.PendingResolution)
        {
            throw new InvalidOperationException("Only tickets in Pending Resolution can be confirmed.");
        }

        var oldStatus = ticket.Status;
        ticket.Status = TicketStatus.Closed;
        ticket.ResolvedAt = DateTime.UtcNow;
        ticket.AutoCloseAt = null;

        _context.TicketLogs.Add(new TicketLog
        {
            TicketId = ticket.Id,
            ChangedByUserId = endUserId,
            Action = "StatusChanged",
            OldValue = oldStatus.ToString(),
            NewValue = ticket.Status.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();
    }

    public async Task RejectFixAsync(int ticketId, string feedbackMessage, string endUserId)
    {
        var ticket = await _context.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId);

        if (ticket == null)
        {
            throw new KeyNotFoundException($"Ticket {ticketId} not found.");
        }

        if (ticket.CreatedByUserId != endUserId)
        {
            throw new UnauthorizedAccessException("You can only reject fixes for your own tickets.");
        }

        if (ticket.Status != TicketStatus.PendingResolution)
        {
            throw new InvalidOperationException("Only tickets in Pending Resolution can be rejected.");
        }

        var oldStatus = ticket.Status;
        ticket.Status = TicketStatus.InProgress;
        ticket.AutoCloseAt = null;
        ticket.ReminderSentAt = null;
        ticket.TechHasUnread = true; // Alert technician

        // Add user feedback as comment
        if (!string.IsNullOrWhiteSpace(feedbackMessage))
        {
            _context.Comments.Add(new Comment
            {
                TicketId = ticket.Id,
                UserId = endUserId,
                Message = $"[Fix Rejected]: {feedbackMessage.Trim()}",
                IsInternalNote = false,
                CreatedAt = DateTime.UtcNow
            });
        }

        _context.TicketLogs.Add(new TicketLog
        {
            TicketId = ticket.Id,
            ChangedByUserId = endUserId,
            Action = "StatusChanged",
            OldValue = oldStatus.ToString(),
            NewValue = ticket.Status.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();
    }
}
