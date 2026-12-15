namespace HelpDesk.Services;

public class SmtpSettings
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string SenderEmail { get; set; } = "noreply@helpdesk.local";
    public string SenderName { get; set; } = "HelpDesk Enterprise Support";
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool EnableSsl { get; set; } = true;
    public string AppBaseUrl { get; set; } = "https://localhost:7001";
}
