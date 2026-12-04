using InternshipManagement.Web.Models;

namespace InternshipManagement.Tests;

public class InternshipChangeRequestSourceTests
{
    [Theory]
    [InlineData("TOPIC:12", InternshipChangeTypes.Topic, 12UL)]
    [InlineData("INTERNSHIP_PLACE:34", InternshipChangeTypes.InternshipPlace, 34UL)]
    public void TryParse_AcceptsSupportedSourceIds(string value, string expectedType, ulong expectedId)
    {
        var parsed = InternshipChangeRequestSource.TryParse(value, out var type, out var id);

        Assert.True(parsed);
        Assert.Equal(expectedType, type);
        Assert.Equal(expectedId, id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("COMPANY:12")]
    [InlineData("TOPIC:0")]
    [InlineData("TOPIC:not-a-number")]
    [InlineData("TOPIC:12:34")]
    public void TryParse_RejectsMalformedOrUnsupportedValues(string? value)
    {
        var parsed = InternshipChangeRequestSource.TryParse(value, out var type, out var id);

        Assert.False(parsed);
        Assert.Equal(string.Empty, type);
        Assert.Equal(0UL, id);
    }
}
