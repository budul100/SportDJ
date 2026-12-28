using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace SportDJ.Tests.TrackServiceTests;

public class PlaylistTests
    : Base
{
    #region Private Fields

    private readonly string folder = Directory.CreateTempSubdirectory().FullName;

    #endregion Private Fields

    #region Public Methods

    [Fact]
    public void Get_AnsiPlaylistWithBom_ReturnsAllEntries()
    {
        const string firstEntry = "First.mp3";
        const string umlautEntry = "Über.mp3";

        // Only the existence and the extension of the tracks matter, so empty files are sufficient
        var firstPath = Path.Combine(
            path1: folder,
            path2: firstEntry);
        var umlautPath = Path.Combine(
            path1: folder,
            path2: umlautEntry);

        File.WriteAllBytes(
            path: firstPath,
            bytes: []);
        File.WriteAllBytes(
            path: umlautPath,
            bytes: []);

        // UTF-8 signature followed by ANSI text. There is no header line, so that the signature precedes the first entry
        var playlistPath = Path.Combine(
            path1: folder,
            path2: "Playlist.m3u");
        byte[] content =
        [
            .. Encoding.UTF8.Preamble,
            .. Encoding.Latin1.GetBytes($"{firstEntry}\r\n{umlautEntry}\r\n"),
        ];

        File.WriteAllBytes(
            path: playlistPath,
            bytes: content);

        var trackService = CreateTrackService();

        var tracks = trackService.Get(
            paths: [playlistPath]).ToArray();

        Assert.Equal(
            expected: [firstPath, umlautPath],
            actual: tracks.Select(t => t.Path));
    }

    #endregion Public Methods

    #region Protected Methods

    protected override void Dispose(bool isDisposing)
    {
        base.Dispose(isDisposing);

        if (isDisposing)
        {
            try
            {
                Directory.Delete(
                    path: folder,
                    recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The worker of the track service may still read a file, the folder then remains in the temp directory
            }
        }
    }

    #endregion Protected Methods
}
