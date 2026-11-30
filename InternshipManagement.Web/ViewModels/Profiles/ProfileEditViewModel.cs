using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace InternshipManagement.Web.ViewModels.Profiles;

public class ProfileEditViewModel : IValidatableObject
{
    [Display(Name = "Lớp")]
    [StringLength(100)]
    public string? ClassName { get; set; }

    [Display(Name = "Ngành")]
    public ulong? MajorId { get; set; }

    public List<SelectListItem> MajorOptions { get; set; } = new();

    [Display(Name = "Kỹ năng")]
    [StringLength(2000)]
    public string? Skills { get; set; }

    [Display(Name = "Sở thích")]
    [StringLength(2000)]
    public string? Interests { get; set; }

    [Display(Name = "GPA tự khai (không bắt buộc)")]
    [Range(typeof(decimal), "0", "10")]
    public decimal? Gpa { get; set; }

    [Display(Name = "Thang điểm GPA")]
    public int GpaScale { get; set; } = 4;

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (GpaScale is not (4 or 10)) yield return new ValidationResult("Chọn thang điểm 4 hoặc 10.", [nameof(GpaScale)]);
        if (Gpa.HasValue && Gpa > GpaScale) yield return new ValidationResult("GPA không được vượt thang điểm đã chọn.", [nameof(Gpa)]);
    }

    [Display(Name = "CV (PDF, tối đa 5 MB)")]
    public IFormFile? CvFile { get; set; }

    public string? ExistingCvFileName { get; set; }

    [Display(Name = "Chuyên môn")]
    [StringLength(1000)]
    public string? LecturerSpecialty { get; set; }

    public bool IsStudent { get; set; }
    public bool IsLecturer { get; set; }
}
