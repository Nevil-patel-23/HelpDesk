
namespace HelpDesk.Services;

public class BrevoSettings
{
    public string ApiKey { get; set; } = string.Empty;

    public string SenderEmail { get; set; } = string.Empty;

    public string SenderName { get; set; } = "HelpDesk Enterprise Support";

    public string AppBaseUrl { get; set; } = "http://localhost:5145";
}
