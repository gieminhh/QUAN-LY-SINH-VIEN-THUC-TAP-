using System.ComponentModel.DataAnnotations;
using InternshipManagement.Web.Services.Matching;
using InternshipManagement.Web.ViewModels.Profiles;
using InternshipManagement.Web.ViewModels.Topics;

namespace InternshipManagement.Tests;

public class TopicFitTests
{
    [Theory] [InlineData("3.25",true)] [InlineData("4",true)] [InlineData("4.01",false)] [InlineData("-0.01",false)]
    public void TopicGpaReferenceValidatesDecimalBounds(string value, bool expected)
    {
        var model = new TopicCreateEditViewModel { RecommendedGpa4 = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture) };
        var context = new ValidationContext(model) { MemberName = nameof(model.RecommendedGpa4) };
        Assert.Equal(expected, Validator.TryValidateProperty(model.RecommendedGpa4, context, []));
    }
    [Fact] public void FullMatchHasThreeExplainedCriteria()
    {
        var fit = TopicFitScorer.Evaluate("C#, SQL", "Trí tuệ nhân tạo", 3.5m, "C#, SQL", "tri tue nhan tao", 3m);
        Assert.Equal(100m, fit.Score); Assert.Equal(3, fit.EvidenceCount);
        Assert.All(fit.Criteria, c => Assert.NotEmpty(c.Explanation));
    }
    [Fact] public void CSharpAndCppAndSqlAreNotFalseSubstringMatches()
    {
        Assert.Equal(0m, TopicFitScorer.Evaluate("C++, MySQL", null, null, "C#, SQL", null, null).Score);
    }
    [Fact] public void WeightedScoreUsesDeclaredWeights()
    {
        var fit = TopicFitScorer.Evaluate("C#", "AI", 1.5m, "C#, SQL", "AI", 3m);
        Assert.Equal(65m, fit.Score); // 50*.5 + 30*1 + 20*.5
    }
    [Fact] public void MissingGpaOrReferenceDoesNotInventThreshold()
    {
        Assert.Null(TopicFitScorer.Evaluate(null, null, 3m, null, null, null).Score);
        Assert.Null(TopicFitScorer.Evaluate(null, null, null, null, null, 3m).Score);
        Assert.Null(TopicFitScorer.Evaluate(null, null, 8m, null, null, 3m).Score);
    }
    [Fact] public void PartialDataIsExplicitAndReweighted()
    {
        var fit = TopicFitScorer.Evaluate("SQL", null, null, "SQL", "AI", 3m);
        Assert.Equal(100m, fit.Score); Assert.Equal(1, fit.EvidenceCount);
        Assert.Equal(2, fit.Criteria.Count(c => c.Score == null));
    }
    [Fact] public void DuplicatedTagsCannotInflateScore()
    {
        Assert.Equal(50m, TopicFitScorer.Evaluate("SQL, SQL", null, null, "SQL, SQL, C#", null, null).Score);
    }
    [Theory] [InlineData(8,10,true)] [InlineData(4,4,true)] [InlineData(5,4,false)] [InlineData(-1,4,false)] [InlineData(2,0,false)] [InlineData(2,5,false)]
    public void ProfileValidatesGpaAndExplicitScale(int gpa, int scale, bool expected)
    {
        var model = new ProfileEditViewModel { Gpa = gpa, GpaScale = scale };
        Assert.Equal(expected, Validator.TryValidateObject(model, new ValidationContext(model), [], true));
    }
}
