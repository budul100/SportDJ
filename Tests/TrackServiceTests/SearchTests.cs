using System.Linq;
using Xunit;

namespace SportDJ.Tests.TrackServiceTests;

public class SearchTests
    : Base
{
    #region Public Methods

    [Fact]
    public void Search_Term_ReturnsMatchingTracks()
    {
        var trackService = CreateTrackService();

        var tracks = trackService.Get(
            paths: [SamplesPath]).ToArray();

        Assert.Equal(3, tracks.Length);

        var result1 = trackService.Search(" ");

        Assert.False(result1?.Count() > 0);

        var result2 = trackService.Search("3");

        Assert.NotNull(result2);
        Assert.Single(result2);

        var result3 = trackService.Search("sample");

        Assert.NotNull(result3);
        Assert.Equal(3, result3.Count());
    }

    #endregion Public Methods
}
