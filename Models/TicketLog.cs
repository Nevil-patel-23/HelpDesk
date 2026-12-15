using System.ComponentModel.DataAnnotations;

namespace HelpDesk.Models;

public class TicketLog
{
    public int Id { get; set; }

    public int TicketId { get; set; }
    public virtual Ticket Ticket { get; set; } = null!;

    [Required]
    public string ChangedByUserId { get; set; } = string.Empty;
    public virtual ApplicationUser ChangedByUser { get; set; } = null!;

    [Required]
    [MaxLength(100)]
    public string Action { get; set; } = string.Empty;

    public string? OldValue { get; set; }

    public string? NewValue { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
