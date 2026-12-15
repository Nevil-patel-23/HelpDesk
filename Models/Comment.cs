using System.ComponentModel.DataAnnotations;

namespace HelpDesk.Models;

public class Comment
{
    public int Id { get; set; }

    public int TicketId { get; set; }
    public virtual Ticket Ticket { get; set; } = null!;

    [Required]
    public string UserId { get; set; } = string.Empty;
    public virtual ApplicationUser User { get; set; } = null!;

    [Required]
    public string Message { get; set; } = string.Empty;

    public bool IsInternalNote { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
