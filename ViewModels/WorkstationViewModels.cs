using System.ComponentModel.DataAnnotations;

namespace HelpDesk.ViewModels;

public class WorkstationViewModel
{
    public int ActiveAssignedCount { get; set; }
    public int ResolvedTicketsCount { get; set; }
    public string AvgResolutionTimeFormatted { get; set; } = "N/A";
    public List<TicketItemViewModel> Tickets { get; set; } = new();
    public string ActiveTab { get; set; } = "active";
    public string? SearchQuery { get; set; }
    public int CurrentPage { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int TotalCount { get; set; }
    public int PageSize { get; set; } = 10;
}

public class SubmitResolutionViewModel
{
    public int TicketId { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Step-by-step resolution instructions are required.")]
    [Display(Name = "Step-by-step Resolution Instructions")]
    public string ResolutionNotes { get; set; } = string.Empty;
}
