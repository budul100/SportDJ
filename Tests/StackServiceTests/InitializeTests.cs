using System.Diagnostics;
using System.Linq;
using System.Threading;
using Moq;
using SportDJ.Commons.Models.Contents;
using Xunit;

namespace SportDJ.Tests.StackServiceTests;

[Collection(Base.CollectionName)]
public class InitializeTests
    : Base
{
    #region Public Methods

    [Fact]
    public void Initialize_SampleFolder_LoadsEntriesWithAnalyzedTracks()
    {
        var tracksHandled = 0;

        TrackUpdatedMock
            .Setup(e => e.Publish(It.IsAny<Track>()))
            .Callback(() => tracksHandled++);

        var stackService = CreateStackService();

        stackService.Initialize(
            player: Player,
            paths: [SamplesPath]);

        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.ElapsedMilliseconds < 5000)
        {
            if (tracksHandled >= 6) { break; }
            Thread.Sleep(200);
        }

        Assert.Equal(
            expected: 3,
            actual: stackService.Entries.Count);

        Assert.True(stackService.Entries.All(e => e.Track.Start > 0));
        Assert.True(stackService.Entries.All(e => e.Track.End > 0));
        Assert.True(stackService.Entries.All(e => e.Track.Cue < e.Track.End));

        Assert.True(stackService.Track != default);
    }

    #endregion Public Methods
}