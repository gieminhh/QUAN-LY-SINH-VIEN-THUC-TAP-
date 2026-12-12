using InternshipManagement.Web.Services.Matching;

namespace InternshipManagement.Tests;

public class MatchingScenarioTests
{
    [Theory] [InlineData(0,0)] [InlineData(1,1)] [InlineData(3,3)] [InlineData(-1,0)]
    public void CompetingStudentsRespectZeroOneAndManyPlaces(int capacity, int expected)
    {
        var ids = new[] { "a", "b", "c" };
        var result = GreedyMatcher.Match(ids, ids.ToDictionary(s => s, _ => new List<ulong> { 1 }), new Dictionary<ulong,int> { [1] = capacity });
        Assert.Equal(expected, result.Matches.Count);
        Assert.Equal(3-expected, result.UnmatchedStudentIds.Count);
        Assert.Equal(expected, result.Trace.Count(t => t.Decision == GreedyDecision.Matched));
    }
    [Fact] public void DuplicateStudentCannotConsumeSecondPlaceOrAppearAsUnmatched()
    {
        var result = GreedyMatcher.Match(["a", "a", "b"], new Dictionary<string,List<ulong>> { ["a"]=[1], ["b"]=[1] }, new Dictionary<ulong,int> { [1]=2 });
        Assert.Equal(2, result.Matches.Count); Assert.Empty(result.UnmatchedStudentIds);
        Assert.Single(result.Trace, t => t.Decision == GreedyDecision.DuplicateStudent);
    }
    [Fact] public void TraceExplainsSkippedDuplicateUnknownAndFullChoices()
    {
        var result = GreedyMatcher.Match(["a"], new Dictionary<string,List<ulong>> { ["a"]=[99,1,1,2] }, new Dictionary<ulong,int> { [1]=0,[2]=1 });
        Assert.Equal(new[] { GreedyDecision.UnknownTopic, GreedyDecision.Full, GreedyDecision.DuplicatePreference, GreedyDecision.Matched }, result.Trace.Select(t => t.Decision));
        var last = result.Trace.Last(); Assert.Equal(4,last.ChoiceOrder); Assert.Equal(1,last.RemainingBefore); Assert.Equal(0,last.RemainingAfter);
        Assert.All(result.Trace,t => Assert.NotEmpty(t.Explanation));
    }
    [Fact] public void MissingAndEmptyPreferencesAreExplainedWithoutFabricatingMatch()
    {
        var result = GreedyMatcher.Match(["a","b"], new Dictionary<string,List<ulong>> { ["b"]=[] }, new Dictionary<ulong,int> { [1]=10 });
        Assert.Empty(result.Matches); Assert.Equal(2,result.Trace.Count(t=>t.Decision==GreedyDecision.NoPreferences));
    }
    [Fact] public void EqualPriorityUsesSuppliedOrderAndPreservesInputs()
    {
        var preferences = new Dictionary<string,List<ulong>> { ["b"]=[1], ["a"]=[1] };
        var capacity = new Dictionary<ulong,int> { [1]=1 };
        var result = GreedyMatcher.Match(["b","a"], preferences, capacity);
        Assert.Equal("b",result.Matches.Single().StudentId); Assert.Equal(1,capacity[1]); Assert.Equal([1UL],preferences["a"]);
    }
    [Fact] public void RepeatedRunsProduceIdenticalExplainableTrace()
    {
        var preferences = new Dictionary<string,List<ulong>> { ["a"]=[1,2], ["b"]=[1,2] };
        var first=GreedyMatcher.Match(["a","b"],preferences,new Dictionary<ulong,int>{[1]=1,[2]=1});
        var second=GreedyMatcher.Match(["a","b"],preferences,new Dictionary<ulong,int>{[1]=1,[2]=1});
        Assert.Equal(first.Trace,second.Trace);
    }
}
