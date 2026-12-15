using System.ComponentModel.DataAnnotations;

namespace HelpDesk.Models;

public class Attachment
{
    public int Id { get; set; }

    public int TicketId { get; set; }
    public virtual Ticket Ticket { get; set; } = null!;

    [Required]
    [MaxLength(500)]
    public string FilePath { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    public string OriginalFileName { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    [MaxLength(100)]
    public string ContentType { get; set; } = "application/octet-stream";

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
