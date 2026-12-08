using Microsoft.AspNetCore.Mvc.Rendering;

namespace InternshipManagement.Web.ViewModels;

public class SupervisionIndexViewModel
{
    public ulong SelectedCampaignId { get; set; }
    public ulong? SelectedPlaceId { get; set; }
    public string StatusFilter { get; set; } = "ALL"; // ALL, UNASSIGNED, MISSING_ADVISOR, MISSING_MENTOR, COMPLETED
    public string? Keyword { get; set; }

    public int TotalApprovedStudents { get; set; }
    public int AssignedAdvisorCount { get; set; }
    public int AssignedMentorCount { get; set; }
    public int FullyAssignedCount { get; set; }

    public List<SelectListItem> Campaigns { get; set; } = new();
    public List<SelectListItem> InternshipPlaces { get; set; } = new();
    public List<SelectListItem> AvailableAdvisors { get; set; } = new();
    public List<SupervisionStudentRowVm> Students { get; set; } = new();
}

public class SupervisionStudentRowVm
{
    public ulong RegistrationId { get; set; }
    public string StudentUserId { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string? StudentEmail { get; set; }
    public ulong InternshipPlaceId { get; set; }
    public string InternshipPlaceName { get; set; } = string.Empty;
    public string? PositionTitle { get; set; }

    public string? AdvisorUserId { get; set; }
    public string? AdvisorName { get; set; }

    public ulong? CompanyMentorId { get; set; }
    public string? CompanyMentorName { get; set; }
    public string? CompanyMentorPhone { get; set; }

    public DateTime? SupervisionAssignedAt { get; set; }
    public string? SupervisionNote { get; set; }
}