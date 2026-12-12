using System.Text;

namespace InternshipManagement.Web.Models;

internal static class Sprint3Values
{
    public const string ConflictMessage = "Dữ liệu đã thay đổi. Hãy tải lại trang trước khi lưu.";
    public static DateTime VietnamNow => DateTime.UtcNow.AddHours(7);

    public static bool ValidDate(DateTime value) => value.Year >= 1000;

    public static bool ValidTitle(string title) =>
        !string.IsNullOrWhiteSpace(title) && title.Trim().Length <= 250;

    public static bool FitsText(string? value) =>
        value == null || Encoding.UTF8.GetByteCount(value.Trim()) <= 65_535;

    public static DateTime NextVersion(DateTime previous)
    {
        var ticks = DateTime.UtcNow.Ticks;
        return new DateTime(Math.Max(ticks - ticks % 10, previous.Ticks + 10), DateTimeKind.Utc);
    }
}
