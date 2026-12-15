using System.ComponentModel.DataAnnotations;
using HelpDesk.Data;
using HelpDesk.Models.Enums;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HelpDesk.ViewModels;

public class AdminDashboardViewModel
{
    public int TotalTickets { get; set; }
    public int OpenTickets { get; set; }
    public int InProgressTickets { get; set; }
    public int PendingResolutionTickets { get; set; }
    public int ClosedTickets { get; set; }
    public string MeanTimeToResolveFormatted { get; set; } = "N/A";
    public Dictionary<string, int> StatusDistribution { get; set; } = new();
    public Dictionary<string, int> CategoryDistribution { get; set; } = new();
    public Dictionary<string, int> PriorityDistribution { get; set; } = new();
    public List<TicketItemViewModel> RecentTickets { get; set; } = new();
    public int UnassignedTicketsCount { get; set; }
}

public class TechnicianOption
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int ActiveTicketCount { get; set; }
}

public class AssignTicketViewModel
{
    public int TicketId { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? CurrentTechnicianId { get; set; }

    [Required(ErrorMessage = "Please select a technician.")]
    public string SelectedTechnicianId { get; set; } = string.Empty;

    public List<TechnicianOption> Technicians { get; set; } = new();
}

public class AllTicketsFilterViewModel
{
    public string? SearchQuery { get; set; }
    public TicketStatus? Status { get; set; }
    public TicketPriority? Priority { get; set; }
    public int? CategoryId { get; set; }
    public string? TechnicianId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    public int CurrentPage { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int TotalCount { get; set; }
    public int PageSize { get; set; } = 15;

    public List<TicketItemViewModel> Tickets { get; set; } = new();

    public List<SelectListItem> CategoryOptions { get; set; } = new();
    public List<SelectListItem> TechnicianOptions { get; set; } = new();
}

public class UserManagementItemViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CategoryManagementItemViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int TicketCount { get; set; }
}

public class AdminManagementViewModel
{
    public string ActiveTab { get; set; } = "users";
    public List<UserManagementItemViewModel> Users { get; set; } = new();
    public List<CategoryManagementItemViewModel> Categories { get; set; } = new();
}

public class CreateUserViewModel
{
    [Required(ErrorMessage = "Full Name is required.")]
    [MaxLength(100)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Role is required.")]
    public string Role { get; set; } = DbSeeder.RoleEndUser;

    [Required(ErrorMessage = "Initial password is required.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [DataType(DataType.Password)]
    [Compare("Password", ErrorMessage = "The password and confirmation password do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class EditUserViewModel
{
    public string Id { get; set; } = string.Empty;

    [Required(ErrorMessage = "Full Name is required.")]
    [MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Role is required.")]
    public string Role { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "New password must be at least 8 characters.")]
    [Display(Name = "Reset Password (Optional)")]
    public string? NewPassword { get; set; }
}

public class CategoryFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Category name is required.")]
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}

public class AuditLogItemViewModel
{
    public int Id { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string ChangedByName { get; set; } = string.Empty;
    public string ChangedByEmail { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}

public class TicketAuditViewModel
{
    public int TicketId { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public List<AuditLogItemViewModel> Logs { get; set; } = new();
}
