using HelpDesk.Data;
using HelpDesk.Models;
using HelpDesk.Models.Enums;
using HelpDesk.Services;
using HelpDesk.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HelpDesk.BackgroundServices;

public class TicketAutoCloseWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<BrevoSettings> _brevoSettings;
    private readonly ILogger<TicketAutoCloseWorker> _logger;
    private readonly TimeSpan _checkInterval = TimeSpan.FromSeconds(10);  //Change addmin(10)

    public TicketAutoCloseWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<BrevoSettings> brevoSettings,
        ILogger<TicketAutoCloseWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _brevoSettings = brevoSettings;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("TicketAutoCloseWorker is running.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessPendingTicketsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred executing TicketAutoCloseWorker cycle.");
            }

            try
            {
                await Task.Delay(_checkInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("TicketAutoCloseWorker is stopping.");
    }

    public async Task ProcessPendingTicketsAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var systemUser = await userManager.FindByEmailAsync(DbSeeder.SystemUserEmail);
        if (systemUser == null)
        {
            _logger.LogWarning("System user '{Email}' not found for auto-closure logging.", DbSeeder.SystemUserEmail);
            return;
        }

        var nowUtc = DateTime.UtcNow;
        var baseUrl = _brevoSettings.Value.AppBaseUrl;

        // 1. Tickets that have passed their 72-hour AutoCloseAt deadline
        var overdueTickets = await context.Tickets
            .Where(t => t.Status == TicketStatus.PendingResolution &&
                        t.AutoCloseAt != null &&
                        t.AutoCloseAt <= nowUtc)
            .ToListAsync(cancellationToken);

        foreach (var ticket in overdueTickets)
        {
            try
            {
                // Recheck latest state before saving
                var latestTicket = await context.Tickets.FirstOrDefaultAsync(t => t.Id == ticket.Id, cancellationToken);
                if (latestTicket == null || latestTicket.Status != TicketStatus.PendingResolution || latestTicket.AutoCloseAt == null || latestTicket.AutoCloseAt > DateTime.UtcNow)
                {
                    continue; // Status changed or confirmed by user concurrently
                }

                var oldStatus = latestTicket.Status.ToString();
                latestTicket.Status = TicketStatus.Closed;
                latestTicket.ResolvedAt = DateTime.UtcNow;
                latestTicket.AutoCloseAt = null;

                context.TicketLogs.Add(new Models.TicketLog
                {
                    TicketId = latestTicket.Id,
                    ChangedByUserId = systemUser.Id,
                    Action = "AutoClosed",
                    OldValue = oldStatus,
                    NewValue = TicketStatus.Closed.ToString(),
                    Timestamp = DateTime.UtcNow
                });

                await context.SaveChangesAsync(cancellationToken);
                _logger.LogInformation("Ticket #{TicketNumber} automatically closed after 72 hours.", latestTicket.TicketNumber);
            }
            catch (DbUpdateConcurrencyException)
            {
                _logger.LogInformation("Concurrency conflict detected for ticket #{TicketNumber}. User may have acted simultaneously.", ticket.TicketNumber);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to auto-close ticket #{TicketNumber}.", ticket.TicketNumber);
            }
        }

        // 2. Send 24-hour reminder for tickets at 48 hours after resolution submission
        // (i.e. AutoCloseAt is within 24 hours from now, but still in future, and ReminderSentAt is null)
        var reminderCandidates = await context.Tickets
            .Include(t => t.CreatedByUser)
            .Where(t => t.Status == TicketStatus.PendingResolution &&
                        t.AutoCloseAt != null &&
                        t.AutoCloseAt > nowUtc &&
                        t.AutoCloseAt <= nowUtc.AddMinutes(1) && //Change here addhour(24)
                        t.ReminderSentAt == null)
            .ToListAsync(cancellationToken);

        foreach (var ticket in reminderCandidates)
        {
            if (ticket.CreatedByUser == null || string.IsNullOrEmpty(ticket.CreatedByUser.Email))
            {
                continue;
            }

            try
            {
                var ticketUrl = $"{baseUrl.TrimEnd('/')}/TicketLinks/Details/{ticket.Id}";
                var sent = await emailService.SendAutoCloseReminderEmailAsync(ticket, ticket.CreatedByUser, ticketUrl);

                if (sent)
                {
                    ticket.ReminderSentAt = DateTime.UtcNow;
                    await context.SaveChangesAsync(cancellationToken);
                    _logger.LogInformation("24-hour reminder email sent for ticket #{TicketNumber}.", ticket.TicketNumber);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send 24-hour reminder for ticket #{TicketNumber}.", ticket.TicketNumber);
            }
        }
    }
}
