using System.IO.Compression;
using System.Text;
using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.Services;

public static class AssignmentChangeFiles
{
    public const int MaxBytes = 10 * 1024 * 1024;

    public static async Task<(AssignmentChangeDocument? Document, string? Error)> Read(IFormFile? file)
    {
        if (file is null) return (null, null);
        if (file.Length <= 0 || file.Length > MaxBytes) return (null, "Tài liệu phải có dữ liệu và không vượt quá 10 MB.");
        var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
        var ext = Path.GetExtension(name).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.Any(char.IsControl)) return (null, "Tên tài liệu không hợp lệ hoặc dài quá 255 ký tự.");
        var contentType = ext switch { ".pdf" => "application/pdf", ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", _ => null };
        if (contentType is null) return (null, "Chỉ nhận PDF, DOCX, PNG hoặc JPG.");
        await using var input = file.OpenReadStream();
        using var output = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(buffer)) > 0)
        {
            if (output.Length + read > MaxBytes) return (null, "Tài liệu không được vượt quá 10 MB.");
            output.Write(buffer, 0, read);
        }
        var data = output.ToArray();
        var valid = ext switch
        {
            ".pdf" => data.AsSpan().StartsWith("%PDF-"u8),
            ".png" => data.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".jpg" or ".jpeg" => data.AsSpan().StartsWith(new byte[] { 255, 216, 255 }),
            ".docx" => IsDocx(data), _ => false
        };
        if (!valid) return (null, "Nội dung tệp không khớp định dạng tài liệu đã chọn.");
        return (new AssignmentChangeDocument { FileName = name, ContentType = contentType, Data = data }, null);
    }

    private static bool IsDocx(byte[] data)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
            return zip.GetEntry("[Content_Types].xml") is not null && zip.GetEntry("word/document.xml") is not null &&
                !zip.Entries.Any(e => e.FullName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase));
        }
        catch (InvalidDataException) { return false; }
    }
}
