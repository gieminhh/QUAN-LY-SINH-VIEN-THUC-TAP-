namespace InternshipManagement.Web.Services.Matching;

public sealed record GreedyMatchResult(
    List<(string StudentId, ulong TopicId)> Matches,
    List<string> UnmatchedStudentIds)
{
    public List<GreedyMatchStep> Trace { get; init; } = [];
}

public enum GreedyDecision { DuplicateStudent, DuplicatePreference, UnknownTopic, Full, Matched, NoPreferences, Unmatched }
public sealed record GreedyMatchStep(string StudentId, ulong? TopicId, int? ChoiceOrder,
    GreedyDecision Decision, int? RemainingBefore, int? RemainingAfter, string Explanation);

public static class GreedyMatcher
{
    public static GreedyMatchResult Match(
        IReadOnlyList<string> studentIds,
        IReadOnlyDictionary<string, List<ulong>> preferencesByStudent,
        IReadOnlyDictionary<ulong, int> topicCapacities)
    {
        var remainingCapacity = topicCapacities.ToDictionary(
            topic => topic.Key,
            topic => Math.Max(0, topic.Value));
        var matches = new List<(string StudentId, ulong TopicId)>();
        var unmatchedStudentIds = new List<string>();
        var seenStudents = new HashSet<string>();
        var trace = new List<GreedyMatchStep>();

        foreach (var studentId in studentIds)
        {
            if (!seenStudents.Add(studentId))
            {
                trace.Add(new(studentId, null, null, GreedyDecision.DuplicateStudent, null, null, "Bỏ qua sinh viên lặp trong danh sách xét."));
                continue;
            }

            var assigned = false;
            var seenTopics = new HashSet<ulong>();
            if (preferencesByStudent.TryGetValue(studentId, out var preferences))
            {
                var choiceOrder = 0;
                foreach (var topicId in preferences)
                {
                    choiceOrder++;
                    if (!seenTopics.Add(topicId))
                    {
                        trace.Add(new(studentId, topicId, choiceOrder, GreedyDecision.DuplicatePreference, null, null, "Bỏ qua lựa chọn trùng đề tài."));
                        continue;
                    }
                    if (!remainingCapacity.TryGetValue(topicId, out var capacity))
                    {
                        trace.Add(new(studentId, topicId, choiceOrder, GreedyDecision.UnknownTopic, null, null, "Đề tài không có trong danh sách chỉ tiêu hợp lệ."));
                        continue;
                    }
                    if (capacity <= 0)
                    {
                        trace.Add(new(studentId, topicId, choiceOrder, GreedyDecision.Full, capacity, capacity, "Đề tài đã hết chỉ tiêu còn lại."));
                        continue;
                    }

                    matches.Add((studentId, topicId));
                    remainingCapacity[topicId] = capacity - 1;
                    trace.Add(new(studentId, topicId, choiceOrder, GreedyDecision.Matched, capacity, capacity - 1, "Ghép vào lựa chọn đầu tiên còn chỉ tiêu theo thứ tự xét."));
                    assigned = true;
                    break;
                }
            }

            if (!assigned)
            {
                if (preferences is null || preferences.Count == 0)
                    trace.Add(new(studentId, null, null, GreedyDecision.NoPreferences, null, null, "Sinh viên không có lựa chọn trong đầu vào xét ghép."));
                unmatchedStudentIds.Add(studentId);
                trace.Add(new(studentId, null, null, GreedyDecision.Unmatched, null, null, "Chưa ghép: không có lựa chọn hoặc các lựa chọn đều không còn chỉ tiêu hợp lệ."));
            }
        }

        return new GreedyMatchResult(matches, unmatchedStudentIds) { Trace = trace };
    }
}
