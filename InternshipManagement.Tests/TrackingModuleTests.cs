using InternshipManagement.Web.Services;
using Xunit;

namespace InternshipManagement.Tests;

public class MatchingEngineTests
{
    static MatchInput Input() => new(
        new() { [1] = new ulong[] { 10, 20 }, [2] = new ulong[] { 10, 20 }, [3] = new ulong[] { 10, 20 } },
        new() { [10] = new ulong[] { 2, 1, 3 }, [20] = new ulong[] { 1, 2, 3 } },
        new() { [10] = 1, [20] = 2 }, new(), new ulong[] { 1, 2, 3 });

    [Fact]
    public void SerialDictatorship_GivesEarlierStudentFirstChoice()
    {
        var r = MatchingEngine.Run(Input(), true);
        Assert.Equal(10UL, r.Pairs[1]);
        Assert.Equal(20UL, r.Pairs[2]);
        Assert.Equal(20UL, r.Pairs[3]);
    }

    [Fact]
    public void DeferredAcceptance_FollowsLecturerPriority()
    {
        var r = MatchingEngine.Run(Input(), false);
        Assert.Equal(10UL, r.Pairs[2]);
        Assert.Empty(r.Blocking);
    }

    [Fact]
    public void LockedPairsAreKept()
    {
        var d = Input() with { Locked = new() { [3] = 10 } };
        Assert.Equal(10UL, MatchingEngine.Run(d, false).Pairs[3]);
    }

    [Fact]
    public void InvalidOrderIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => MatchingEngine.Run(Input() with { Order = new ulong[] { 1, 1, 3 } }, true));
    }
}
