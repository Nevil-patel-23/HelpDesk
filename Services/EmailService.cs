using HelpDesk.Models;
using HelpDesk.Services.Interfaces;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using Microsoft.Extensions.Options;

namespace HelpDesk.Services;

public class EmailService : IEmailService
{
    private readonly BrevoSettings _settings;
    private readonly ILogger<EmailService> _logger;
    private readonly HttpClient _httpClient;

    public EmailService(
        HttpClient httpClient,
        IOptions<BrevoSettings> settings,
        ILogger<EmailService> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<bool> SendResolutionSubmittedEmailAsync(Ticket ticket, ApplicationUser endUser, ApplicationUser? technician, string ticketUrl)
    {
        var subject = $"[Resolution Submitted] Ticket #{ticket.TicketNumber}: {ticket.Title}";
        var techName = technician?.FullName ?? "Assigned Support Technician";
        var autoCloseIst = FormatToIst(ticket.AutoCloseAt);

        var body = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <style>
        body {{ font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; color: #333; line-height: 1.6; background-color: #f8fafc; margin: 0; padding: 20px; }}
        .container {{ max-width: 600px; margin: 0 auto; background: #ffffff; border-radius: 8px; border: 1px solid #e2e8f0; overflow: hidden; }}
        .header {{ background-color: #2563eb; color: #ffffff; padding: 24px; text-align: center; }}
        .content {{ padding: 24px; }}
        .box {{ background: #f1f5f9; border-left: 4px solid #2563eb; padding: 16px; margin: 20px 0; border-radius: 4px; }}
        .deadline {{ color: #b45309; font-weight: bold; background: #fef3c7; padding: 12px; border-radius: 4px; margin: 15px 0; }}
        .btn {{ display: inline-block; background-color: #2563eb; color: #ffffff !important; text-decoration: none; padding: 12px 24px; border-radius: 6px; font-weight: bold; margin-top: 15px; }}
        .footer {{ font-size: 12px; color: #64748b; text-align: center; padding: 16px; border-top: 1px solid #e2e8f0; }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h2 style='margin:0;'>Resolution Proposed</h2>
        </div>
        <div class='content'>
            <p>Hello {System.Net.WebUtility.HtmlEncode(endUser.FullName)},</p>
            <p>Technician <strong>{System.Net.WebUtility.HtmlEncode(techName)}</strong> has submitted a resolution for your ticket:</p>
            
            <p><strong>Ticket:</strong> #{ticket.TicketNumber} &mdash; {System.Net.WebUtility.HtmlEncode(ticket.Title)}</p>
            
            <div class='box'>
                <h4 style='margin-top:0;'>Step-by-step Resolution Instructions:</h4>
                <div style='white-space: pre-wrap;'>{System.Net.WebUtility.HtmlEncode(ticket.ResolutionNotes ?? "No resolution notes provided.")}</div>
            </div>

            <div class='deadline'>
                ⚠️ Please review and verify this fix. This ticket will automatically close on <strong>{autoCloseIst}</strong> if no action is taken.
            </div>

            <p>Please log in to your account to either <strong>Confirm & Close</strong> or <strong>Reject & Reopen</strong> this ticket.</p>
            <p style='text-align: center;'><a href='{ticketUrl}' class='btn'>Review Ticket #{ticket.TicketNumber}</a></p>
        </div>
        <div class='footer'>
            HelpDesk Internal Enterprise Portal &bull; Automated Notification
        </div>
    </div>
</body>
</html>";

        return await SendEmailAsync(endUser.Email!, endUser.FullName, subject, body);
    }

    public async Task<bool> SendUrgentTicketCreatedEmailAsync(Ticket ticket, IEnumerable<ApplicationUser> admins, string ticketUrl)
    {
        var subject = $"🚨 [URGENT TICKET CREATED] #{ticket.TicketNumber}: {ticket.Title}";
        var createdIst = FormatToIst(ticket.CreatedAt);

        var body = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <style>
        body {{ font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; color: #333; line-height: 1.6; background-color: #f8fafc; margin: 0; padding: 20px; }}
        .container {{ max-width: 600px; margin: 0 auto; background: #ffffff; border-radius: 8px; border: 1px solid #e2e8f0; overflow: hidden; }}
        .header {{ background-color: #dc2626; color: #ffffff; padding: 24px; text-align: center; }}
        .content {{ padding: 24px; }}
        .box {{ background: #fef2f2; border-left: 4px solid #dc2626; padding: 16px; margin: 20px 0; border-radius: 4px; }}
        .btn {{ display: inline-block; background-color: #dc2626; color: #ffffff !important; text-decoration: none; padding: 12px 24px; border-radius: 6px; font-weight: bold; margin-top: 15px; }}
        .footer {{ font-size: 12px; color: #64748b; text-align: center; padding: 16px; border-top: 1px solid #e2e8f0; }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h2 style='margin:0;'>Urgent Ticket Alert</h2>
        </div>
        <div class='content'>
            <p>Attention Administrator,</p>
            <p>A new <strong>URGENT</strong> priority ticket has been submitted and requires prompt triage and technician assignment.</p>
            
            <p><strong>Ticket ID:</strong> #{ticket.TicketNumber}<br>
               <strong>Title:</strong> {System.Net.WebUtility.HtmlEncode(ticket.Title)}<br>
               <strong>Requester:</strong> {System.Net.WebUtility.HtmlEncode(ticket.CreatedByUser?.FullName ?? "Employee")}<br>
               <strong>Category:</strong> {System.Net.WebUtility.HtmlEncode(ticket.Category?.Name ?? "General")}<br>
               <strong>Submitted At:</strong> {createdIst}</p>
            
            <div class='box'>
                <h4 style='margin-top:0;'>Issue Description:</h4>
                <div style='white-space: pre-wrap;'>{System.Net.WebUtility.HtmlEncode(ticket.Description)}</div>
            </div>

            <p style='text-align: center;'><a href='{ticketUrl}' class='btn'>Assign Ticket #{ticket.TicketNumber}</a></p>
        </div>
        <div class='footer'>
            HelpDesk Internal Enterprise Portal &bull; Administrator Alert
        </div>
    </div>
</body>
</html>";

        var allSucceeded = true;
        foreach (var admin in admins)
        {
            if (!string.IsNullOrEmpty(admin.Email))
            {
                var success = await SendEmailAsync(admin.Email, admin.FullName, subject, body);
                if (!success) allSucceeded = false;
            }
        }
        return allSucceeded;
    }

    public async Task<bool> SendUrgentTicketAssignedEmailAsync(Ticket ticket, ApplicationUser technician, string ticketUrl, bool isReassigned)
    {
        var actionText = isReassigned ? "Reassigned to You" : "Assigned to You";
        var subject = $"🚨 [URGENT TICKET {actionText.ToUpper()}] #{ticket.TicketNumber}: {ticket.Title}";
        var createdIst = FormatToIst(ticket.CreatedAt);

        var body = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <style>
        body {{ font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; color: #333; line-height: 1.6; background-color: #f8fafc; margin: 0; padding: 20px; }}
        .container {{ max-width: 600px; margin: 0 auto; background: #ffffff; border-radius: 8px; border: 1px solid #e2e8f0; overflow: hidden; }}
        .header {{ background-color: #ea580c; color: #ffffff; padding: 24px; text-align: center; }}
        .content {{ padding: 24px; }}
        .box {{ background: #fff7ed; border-left: 4px solid #ea580c; padding: 16px; margin: 20px 0; border-radius: 4px; }}
        .btn {{ display: inline-block; background-color: #ea580c; color: #ffffff !important; text-decoration: none; padding: 12px 24px; border-radius: 6px; font-weight: bold; margin-top: 15px; }}
        .footer {{ font-size: 12px; color: #64748b; text-align: center; padding: 16px; border-top: 1px solid #e2e8f0; }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h2 style='margin:0;'>Urgent Ticket {actionText}</h2>
        </div>
        <div class='content'>
            <p>Hello {System.Net.WebUtility.HtmlEncode(technician.FullName)},</p>
            <p>An <strong>URGENT</strong> priority ticket #{ticket.TicketNumber} has been {actionText.ToLower()} for resolution.</p>
            
            <p><strong>Title:</strong> {System.Net.WebUtility.HtmlEncode(ticket.Title)}<br>
               <strong>Requester:</strong> {System.Net.WebUtility.HtmlEncode(ticket.CreatedByUser?.FullName ?? "Unknown")}<br>
               <strong>Category:</strong> {System.Net.WebUtility.HtmlEncode(ticket.Category?.Name ?? "General")}<br>
               <strong>Submitted At:</strong> {createdIst}<br>
               <strong>Status:</strong> In Progress</p>
            
            <div class='box'>
                <h4 style='margin-top:0;'>Description:</h4>
                <div style='white-space: pre-wrap;'>{System.Net.WebUtility.HtmlEncode(ticket.Description)}</div>
            </div>

            <p style='text-align: center;'><a href='{ticketUrl}' class='btn'>Open Workstation for #{ticket.TicketNumber}</a></p>
        </div>
        <div class='footer'>
            HelpDesk Internal Enterprise Portal &bull; Technician Dispatch
        </div>
    </div>
</body>
</html>";

        return await SendEmailAsync(technician.Email!, technician.FullName, subject, body);
    }

    public async Task<bool> SendAutoCloseReminderEmailAsync(Ticket ticket, ApplicationUser endUser, string ticketUrl)
    {
        var subject = $"⏳ [ACTION REQUIRED] Ticket #{ticket.TicketNumber} will close in 24 hours";
        var autoCloseIst = FormatToIst(ticket.AutoCloseAt);

        var body = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <style>
        body {{ font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; color: #333; line-height: 1.6; background-color: #f8fafc; margin: 0; padding: 20px; }}
        .container {{ max-width: 600px; margin: 0 auto; background: #ffffff; border-radius: 8px; border: 1px solid #e2e8f0; overflow: hidden; }}
        .header {{ background-color: #d97706; color: #ffffff; padding: 24px; text-align: center; }}
        .content {{ padding: 24px; }}
        .box {{ background: #fffbeb; border-left: 4px solid #d97706; padding: 16px; margin: 20px 0; border-radius: 4px; }}
        .btn {{ display: inline-block; background-color: #d97706; color: #ffffff !important; text-decoration: none; padding: 12px 24px; border-radius: 6px; font-weight: bold; margin-top: 15px; }}
        .footer {{ font-size: 12px; color: #64748b; text-align: center; padding: 16px; border-top: 1px solid #e2e8f0; }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h2 style='margin:0;'>24-Hour Auto-Closure Reminder</h2>
        </div>
        <div class='content'>
            <p>Hello {System.Net.WebUtility.HtmlEncode(endUser.FullName)},</p>
            <p>This is a reminder that resolution instructions were provided for your ticket <strong>#{ticket.TicketNumber}: {System.Net.WebUtility.HtmlEncode(ticket.Title)}</strong>.</p>
            
            <div class='box'>
                <p style='margin:0;'><strong>Scheduled Auto-Closure:</strong> {autoCloseIst}</p>
                <p style='margin: 8px 0 0 0;'>If the issue has been resolved, please confirm and close the ticket. If you are still experiencing the problem, you may reject the resolution to reopen the ticket with your assigned technician.</p>
            </div>

            <p style='text-align: center;'><a href='{ticketUrl}' class='btn'>Review Ticket #{ticket.TicketNumber}</a></p>
        </div>
        <div class='footer'>
            HelpDesk Internal Enterprise Portal &bull; Automated Follow-up
        </div>
    </div>
</body>
</html>";

        return await SendEmailAsync(endUser.Email!, endUser.FullName, subject, body);
    }

    private static string FormatToIst(DateTime? utcDateTime)
    {
        if (!utcDateTime.HasValue)
        {
            return "N/A";
        }

        TimeZoneInfo istZone;
        try
        {
            istZone = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        }
        catch
        {
            try
            {
                istZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
            }
            catch
            {
                istZone = TimeZoneInfo.CreateCustomTimeZone("IST", TimeSpan.FromHours(5.5), "India Standard Time", "IST");
            }
        }

        var utc = DateTime.SpecifyKind(utcDateTime.Value, DateTimeKind.Utc);
        var istTime = TimeZoneInfo.ConvertTimeFromUtc(utc, istZone);
        return istTime.ToString("yyyy-MM-dd hh:mm tt 'IST'");
    }


    private async Task<bool> SendEmailAsync(
        string toEmail,
        string toName,
        string subject,
        string htmlBody)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey) ||
            string.IsNullOrWhiteSpace(_settings.SenderEmail))
        {
            _logger.LogWarning(
                "Brevo API key or sender email is missing. Cannot send to {Recipient}.",
                toEmail);

            return false;
        }

        try
        {
            var payload = new
            {
                sender = new
                {
                    email = _settings.SenderEmail,
                    name = _settings.SenderName
                },
                to = new[]
                {
                new
                {
                    email = toEmail,
                    name = toName
                }
            },
                subject,
                htmlContent = htmlBody
            };

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://api.brevo.com/v3/smtp/email");

            request.Headers.Add("api-key", _settings.ApiKey);
            request.Headers.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));

            request.Content = JsonContent.Create(payload);

            using var response = await _httpClient.SendAsync(request);
            var responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Brevo API failed. Recipient: {Recipient}, Status: {StatusCode}, Response: {Response}",
                    toEmail,
                    (int)response.StatusCode,
                    responseBody);

                return false;
            }

            _logger.LogInformation(
                "Brevo accepted email for {Recipient}. Subject: {Subject}",
                toEmail,
                subject);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error sending email through Brevo API to {Recipient}",
                toEmail);

            return false;
        }
    }

}
