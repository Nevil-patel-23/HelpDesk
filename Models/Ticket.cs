using System.ComponentModel.DataAnnotations;
using HelpDesk.Models.Enums;

namespace HelpDesk.Models;

public class Ticket
{
    public int Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string TicketNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Description { get; set; } = string.Empty;

    public TicketStatus Status { get; set; } = TicketStatus.Open;

    public TicketPriority Priority { get; set; } = TicketPriority.Medium;

    public int CategoryId { get; set; }
    public virtual Category Category { get; set; } = null!;

    [Required]
    public string CreatedByUserId { get; set; } = string.Empty;
    public virtual ApplicationUser CreatedByUser { get; set; } = null!;

    public string? AssignedToUserId { get; set; }
    public virtual ApplicationUser? AssignedToUser { get; set; }

    public string? ResolutionNotes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ResolvedAt { get; set; }

    public DateTime? AutoCloseAt { get; set; }

    public DateTime? ReminderSentAt { get; set; }

    public bool UserHasUnread { get; set; } = false;

    public bool TechHasUnread { get; set; } = false;

    // Concurrency token using PostgreSQL xmin
    [Timestamp]
    public uint Version { get; set; }

    // Navigation properties
    public virtual ICollection<Comment> Comments { get; set; } = new List<Comment>();
    public virtual ICollection<Attachment> Attachments { get; set; } = new List<Attachment>();
    public virtual ICollection<TicketLog> Logs { get; set; } = new List<TicketLog>();
}
