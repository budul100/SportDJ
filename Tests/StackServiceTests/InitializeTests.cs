using System.Diagnostics;
using System.Linq;
using System.Threading;
using Xunit;

namespace SportDJ.Tests.StackServiceTests;

[Collection(Base.CollectionName)]
public class InitializeTests
    : Base
{
    #region Private Fields

    private const int PollMilliseconds = 200;
    private const int WaitMilliseconds = 30000;

    #endregion Private Fields

    #region Public Methods

    [Fact]
    public void Initialize_SampleFolder_LoadsEntriesWithAnalyzedTracks()
    {
        var stackService = CreateStackService();

        stackService.Initialize(
            player: Player,
            paths: [SamplesPath]);

        // The analysis runs in the background, so wait until every track is done (generous limit for slow machines)
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.ElapsedMilliseconds < WaitMilliseconds
            && !stackService.Entries.All(e => e.Track?.Start > 0 && e.Track?.End > 0))
        {
            Thread.Sleep(PollMilliseconds);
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