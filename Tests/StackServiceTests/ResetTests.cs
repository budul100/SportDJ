using System.Linq;
using Xunit;

namespace SportDJ.Tests.StackServiceTests;

[Collection(Base.CollectionName)]
public class ResetTests
    : Base
{
    #region Public Methods

    [Fact]
    public void Reset_AfterPlay_KeepsTrackAndRestoresUnplayedEntries()
    {
        var stackService = CreateStackService();

        stackService.Initialize(
            player: Player,
            paths: [SamplesPath]);

        var track = stackService.Track;

        Assert.Equal(
            expected: 3,
            actual: stackService.Entries.Count(e => !e.IsPlayed));

        stackService.Play();

        Assert.Equal(
            expected: 2,
            actual: stackService.Entries.Count(e => !e.IsPlayed));

        Assert.True(stackService.Track == track);

        stackService.Next();

        Assert.False(stackService.Track == track);

        track = stackService.Track;

        stackService.Play();

        Assert.Equal(
            expected: 1,
            actual: stackService.Entries.Count(e => !e.IsPlayed));

        Assert.True(stackService.Track == track);

        stackService.Reset();

        Assert.Equal(
            expected: 3,
            actual: stackService.Entries.Count(e => !e.IsPlayed));

        Assert.True(stackService.Track == track);
    }

    #endregion Public Methods
}