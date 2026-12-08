using System.Globalization;
using System.Text;
using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.Services;

public sealed record GpaSyncRowValidation(ApplicationUser? User, decimal? Gpa, string? Error)
{
    public bool IsValid => User is not null && Gpa.HasValue && Error is null;
}

public static class GpaSyncRowRules
{
    public static GpaSyncRowValidation Validate(
        string? studentCode,
        string? gpaText,
        bool duplicate,
        IReadOnlyCollection<ApplicationUser> students)
    {
        var normalizedCode = studentCode?.Trim();
        if (string.IsNullOrEmpty(normalizedCode))
            return new(null, null, "thiếu mã SV");
        if (duplicate)
            return new(null, null, "mã trùng trong file");

        var matches = students.Where(user =>
            string.Equals(user.StudentCode?.Trim(), normalizedCode, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 0)
            return new(null, null, "mã không tồn tại trong hệ thống");
        if (matches.Count > 1)
            return new(null, null, "mã khớp nhiều user");

        if (!decimal.TryParse(gpaText?.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var gpa) || gpa is < 0 or > 4)
            return new(null, null, "GPA không phải số hoặc ngoài 0-4 (thang 4)");

        var user = matches[0];
        if (user.Gpa.HasValue && !string.Equals(user.GpaSource, "TrainingImport", StringComparison.Ordinal))
            return new(null, null, "không rõ nguồn, không ghi đè");

        return new(user, gpa, null);
    }

    public static string[] ParseCsvRecord(string line)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var closedQuote = false;

        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (inQuotes)
            {
                if (character != '"')
                {
                    field.Append(character);
                    continue;
                }

                if (index + 1 < line.Length && line[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else
                {
                    inQuotes = false;
                    closedQuote = true;
                }
                continue;
            }

            if (character == ',')
            {
                fields.Add(field.ToString());
                field.Clear();
                closedQuote = false;
            }
            else if (character == '"' && field.Length == 0 && !closedQuote)
            {
                inQuotes = true;
            }
            else if (closedQuote)
            {
                throw new FormatException("Ký tự không hợp lệ sau dấu ngoặc kép.");
            }
            else if (character == '"')
            {
                throw new FormatException("Dấu ngoặc kép không hợp lệ.");
            }
            else
            {
                field.Append(character);
            }
        }

        if (inQuotes)
            throw new FormatException("Thiếu dấu ngoặc kép đóng.");

        fields.Add(field.ToString());
        return fields.ToArray();
    }
}
