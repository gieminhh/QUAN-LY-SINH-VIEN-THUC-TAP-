using System.Globalization;
using System.Text.Json;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Services;

public record Criterion(string Name, int Weight, decimal Max);
public static class Assessment
{
    public static Criterion[] Criteria(string raw)
    {
        var lines = raw.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var list = new List<Criterion>();
        foreach (var line in lines)
        {
            var cells = line.Split('|', StringSplitOptions.TrimEntries);
            if (cells.Length != 3 || cells[0].Length is 0 or > 120 ||
                !int.TryParse(cells[1], out var weight) || weight is < 1 or > 100 ||
                !decimal.TryParse(cells[2], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var max)
                || max is <= 0 or > 1000)
                throw new InvalidDataException("Mỗi dòng cần tên | trọng số % | điểm tối đa.");
            list.Add(new(cells[0],weight,max));
        }
        if (list.Count > 50 || list.Sum(x=>x.Weight)!=100 || list.DistinctBy(x=>x.Name.ToLowerInvariant()).Count()!=list.Count)
            throw new InvalidDataException("Tối đa 50 tiêu chí khác tên, tổng trọng số đúng 100%.");
        return list.ToArray();
    }

    public static decimal Score(Criterion[] criteria, decimal[] marks)
    {
        if (marks.Length != criteria.Length || criteria.Where((c,i)=>marks[i]<0 || marks[i]>c.Max).Any())
            throw new InvalidDataException("Cần đủ điểm thành phần trong thang điểm.");
        return Math.Round(criteria.Select((c,i)=>marks[i]/c.Max*c.Weight/10).Sum(), 3, MidpointRounding.AwayFromZero);
    }

    public static decimal Total(List<Evaluation> scores, int weight, bool hasMentor)
    {
        var teacher = scores.SingleOrDefault(x=>x.Audience=="GV");
        var company = scores.SingleOrDefault(x=>x.Audience=="DN");
        if (teacher == null || hasMentor && (company == null || weight is <=0 or >=100) || !hasMentor && weight!=100)
            throw new InvalidDataException("Thiếu đánh giá hoặc trọng số không hợp lệ. Khi có doanh nghiệp, tỷ trọng GV từ 1 đến 99%.");
        return Math.Round((teacher.Score*weight + (company?.Score??0)*(100-weight))/100,2,MidpointRounding.AwayFromZero);
    }
}

public static class Messages
{
    public static void Notify(this ApplicationDbContext db, string recipient, string message, string? key=null)
        => db.Notices.Add(new Notice { Recipient=recipient, Message=message, Dedup=key??Guid.NewGuid().ToString("N"),CreatedAt=DateTime.UtcNow });
}
