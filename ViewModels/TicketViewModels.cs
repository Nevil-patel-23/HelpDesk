using System.ComponentModel.DataAnnotations;
using HelpDesk.Models.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HelpDesk.ViewModels;

public class TicketItemViewModel
{
    public int Id { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public TicketStatus Status { get; set; }
    public TicketPriority Priority { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string RequesterName { get; set; } = string.Empty;
    public string RequesterEmail { get; set; } = string.Empty;
    public string? AssignedTechnicianName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? AutoCloseAt { get; set; }
    public bool HasUnread { get; set; }
}

public class TicketListViewModel
{
    public List<TicketItemViewModel> Tickets { get; set; } = new();
    public string ActiveTab { get; set; } = "active";
    public string? SearchQuery { get; set; }
    public int CurrentPage { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int TotalCount { get; set; }
    public int PageSize { get; set; } = 10;
}

public class CreateTicketViewModel
{
    [Required(ErrorMessage = "Title is required.")]
    [StringLength(150, ErrorMessage = "Title cannot exceed 150 characters.")]
    [Display(Name = "Ticket Title")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Description is required.")]
    [Display(Name = "Detailed Description")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a priority.")]
    [Display(Name = "Priority Level")]
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;

    [Required(ErrorMessage = "Please select a category.")]
[Range(1, int.MaxValue,
    ErrorMessage = "Please select a valid category.")]
[Display(Name = "Category")]
public int? CategoryId { get; set; }

    public List<SelectListItem> CategoryOptions { get; set; } = new();

    [Display(Name = "Attachments (up to 3 files, 5MB max each: png, jpg, pdf, docx, xlsx, txt)")]
    public List<IFormFile>? Attachments { get; set; }
}

public class AttachmentItemViewModel
{
    public int Id { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string FileSizeFormatted { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; }
}

public class TicketDetailsViewModel
{
    public int Id { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TicketStatus Status { get; set; }
    public TicketPriority Priority { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string RequesterName { get; set; } = string.Empty;
    public string RequesterEmail { get; set; } = string.Empty;
    public string? AssignedTechnicianName { get; set; }
    public string? AssignedTechnicianId { get; set; }
    public string? ResolutionNotes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? AutoCloseAt { get; set; }
    public bool UserHasUnread { get; set; }
    public bool TechHasUnread { get; set; }
    public bool CanConfirmOrReject { get; set; }
    public List<AttachmentItemViewModel> Attachments { get; set; } = new();
}
