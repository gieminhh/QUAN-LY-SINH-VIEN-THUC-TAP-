using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

public enum LoaiTaiLieu
{
    GiayGioiThieu,
    PhieuTiepNhan,
    MinhChung,
    BaoCaoThucTap
}

public enum TrangThaiTaiLieu
{
    ChoXacMinh,
    DaDuyet,
    TuChoi
}

[Table("tai_lieu_thuc_tap")]
public class TaiLieuThucTap
{
    [Key]
    public ulong Id { get; set; }

    [Required]
    [MaxLength(255)]
    [Column("sinh_vien_id")]
    public string SinhVienId { get; set; } = string.Empty;

    [Column("loai_tai_lieu")]
    public LoaiTaiLieu LoaiTaiLieu { get; set; }

    [Column("trang_thai")]
    public TrangThaiTaiLieu TrangThai { get; set; } = TrangThaiTaiLieu.ChoXacMinh;

    [Required]
    [MaxLength(255)]
    [Column("ten_file_goc")]
    public string TenFileGoc { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    [Column("duong_dan_luu")]
    public string DuongDanLuu { get; set; } = string.Empty;

    [Column("ngay_tai", TypeName = "datetime(6)")]
    public DateTime NgayTai { get; set; } = DateTime.UtcNow;

    [MaxLength(255)]
    [Column("nguoi_duyet_id")]
    public string? NguoiDuyetId { get; set; }

    [Column("ngay_duyet", TypeName = "datetime(6)")]
    public DateTime? NgayDuyet { get; set; }

    [Column("ghi_chu", TypeName = "longtext")]
    public string? GhiChu { get; set; }

    [Column("noi_dung_sha256")]
    [MaxLength(64)]
    public string? NoiDungSha256 { get; set; }

    [Column("cho_phep_doi_chieu")]
    public bool ChoPhepDoiChieu { get; set; }

    public virtual ApplicationUser? SinhVien { get; set; }
    public virtual ApplicationUser? NguoiDuyet { get; set; }
}
