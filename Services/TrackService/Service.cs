using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ATL.AudioData;
using ATL.Playlist;
using PropertyModels.Extensions;
using SportDJ.Commons.Assets;
using SportDJ.Commons.Events;
using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Interfaces;
using SportDJ.Commons.Logging;
using SportDJ.Commons.Models.Contents;
using SportDJ.Commons.Models.Settings;
using SportDJ.Services.TrackService.Extensions;

namespace SportDJ.Services.TrackService;

public class Service
    : ITrackService, IDisposable
{
    #region Private Fields

    private readonly ConcurrentQueue<Track> activeRenders = [];
    private readonly ConcurrentQueue<Track> activeUpdates = [];
    private readonly AudioDataIOFactory audioDataIOFactory;
    private readonly CancellationTokenSource cancellationTokenSource = new();
    private readonly IEventAggregator eventAggregator;
    private readonly IEnumerable<ATL.Format> formatsAudio;
    private readonly IEnumerable<ATL.Format> formatsPlaylist;
    private readonly ConcurrentQueue<Track> loadedRenders = [];
    private readonly ConcurrentQueue<Track> loadedTrims = [];
    private readonly ConcurrentQueue<Track> loadedUpdates = [];
    private readonly ConcurrentQueue<Track> otherTrims = [];
    private readonly ConcurrentQueue<Track> otherUpdates = [];
    private readonly SemaphoreSlim pending = new(0);
    private readonly PlaylistIOFactory playlistIOFactory;
    private readonly IStorageService<Set> settingsService;
    private readonly ConcurrentDictionary<string, Track> tracks = [];

    private bool isDisposed;

    #endregion Private Fields

    #region Public Constructors

    public Service(IEventAggregator eventAggregator, IStorageService<Set> settingsService)
    {
        this.eventAggregator = eventAggregator;
        this.settingsService = settingsService;

        playlistIOFactory = PlaylistIOFactory.GetInstance();
        audioDataIOFactory = AudioDataIOFactory.GetInstance();

        formatsAudio = audioDataIOFactory.getFormats()
            .Where(f => f.Readable).ToArray();
        formatsPlaylist = playlistIOFactory.getFormats()
            .Where(f => f.Readable).ToArray();

        var cancellationToken = cancellationTokenSource.Token;

        Task.Run(
            action: () => ShapeTracks(cancellationToken),
            cancellationToken: cancellationToken);
    }

    #endregion Public Constructors

    #region Public Methods

    public void Dispose()
    {
        Dispose(true);

        GC.SuppressFinalize(this);
    }

    public IEnumerable<Track> Get(IEnumerable<string>? paths)
    {
        var filePaths = GetFiles(paths)
            .Select(Path.GetFullPath).ToArray();

        if (filePaths?.Length > 0)
        {
            foreach (var filePath in filePaths)
            {
                var result = GetTrack(filePath);

                if (result != default)
                {
                    Enqueue(otherUpdates, result);
                    Enqueue(otherTrims, result);

                    yield return result;
                }
            }
        }
    }

    public void Play(Track track, bool isPause)
    {
        ArgumentNullException.ThrowIfNull(track);

        if (!isPause)
        {
            track.Counter++;
        }

        var register = new Register
        {
            Start = DateTime.Now
        };

        track.Registers.Add(register);

        Enqueue(activeUpdates, track);
        Enqueue(activeRenders, track);

        eventAggregator.GetEvent<TrackUpdatedEvent>().Publish(track);
    }

    public IEnumerable<Track>? Search(string? search)
    {
        var result = default(IEnumerable<Track>);

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            result = tracks
                .Where(p => p.Value.Contains(search))
                .Select(p => p.Value).ToArray();
        }

        return result;
    }

    public void Stop(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);

        var register = track.Registers.LastOrDefault();

        if (register != default
            && register.Start != default
            && register.End == default)
        {
            register.End = DateTime.Now;
        }
    }

    public void Update(Track? track)
    {
        if (track != default)
        {
            Enqueue(loadedUpdates, track);
            Enqueue(loadedTrims, track);
            Enqueue(loadedRenders, track);
        }
    }

    #endregion Public Methods

    #region Protected Methods

    protected virtual void Dispose(bool isDisposing)
    {
        if (!isDisposed)
        {
            if (isDisposing)
            {
                cancellationTokenSource.Cancel();
            }

            isDisposed = true;
        }
    }

    #endregion Protected Methods

    #region Private Methods

    private static string DecodePlaylist(byte[] bytes)
    {
        try
        {
            // Strict, so that ANSI text with umlauts is not taken for UTF-8
            return new UTF8Encoding(
                encoderShouldEmitUTF8Identifier: false,
                throwOnInvalidBytes: true).GetString(bytes).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            // Strip the UTF-8 signature even when a later ANSI byte triggers the fallback.
            var offset = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble)
                ? Encoding.UTF8.Preamble.Length
                : 0;

            return Encoding.Latin1.GetString(
                bytes: bytes,
                index: offset,
                count: bytes.Length - offset);
        }
    }

    // Every queued track is announced to the worker, so it can sleep while nothing is queued
    private void Enqueue(ConcurrentQueue<Track> queue, Track track)
    {
        queue.Enqueue(track);

        pending.Release();
    }

    private IEnumerable<string> GetFiles(IEnumerable<string>? paths)
    {
        if (paths?.Any() == true)
        {
            var relevants = paths
                .Where(p => !string.IsNullOrWhiteSpace(p)).ToArray();

            foreach (var relevant in relevants)
            {
                if (File.Exists(relevant)
                    && formatsAudio.Any(f => f.IsValidExtension(Path.GetExtension(relevant))))
                {
                    yield return relevant;
                }

                var filePaths = default(IEnumerable<string>?);

                if (File.Exists(relevant)
                    && formatsPlaylist.Any(f => f.IsValidExtension(Path.GetExtension(relevant))))
                {
                    filePaths = GetPlaylistFiles(relevant);
                }
                else if (Directory.Exists(relevant))
                {
                    filePaths = Directory.GetFiles(
                        path: relevant,
                        searchPattern: "*.*",
                        searchOption: SearchOption.TopDirectoryOnly)
                        .Where(p => formatsAudio.Any(f => f.IsValidExtension(Path.GetExtension(p)))
                            || formatsPlaylist.Any(f => f.IsValidExtension(Path.GetExtension(p)))).ToArray();
                }

                var files = GetFiles(filePaths).ToArray();

                foreach (var file in files)
                {
                    yield return file;
                }
            }
        }
    }

    // Relative entries of a playlist are relative to the playlist, missing ones are logged and skipped
    private IEnumerable<string> GetPlaylistFiles(string playlistPath)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(playlistPath));
        var result = new List<string>();

        foreach (var entry in ReadPlaylistEntries(playlistPath))
        {
            var path = !string.IsNullOrWhiteSpace(entry) && !Path.IsPathRooted(entry)
                ? Path.GetFullPath(Path.Combine(folder ?? string.Empty, entry))
                : entry;

            if (File.Exists(path)
                || Directory.Exists(path))
            {
                result.Add(path);
            }
            else
            {
                Log.Warning($"The entry '{entry}' of the playlist '{playlistPath}' does not exist.");
            }
        }

        return result;
    }

    private Track? GetTrack(string path)
    {
        var result = default(Track);

        if (File.Exists(path))
        {
            result = tracks.TryGetValue(
                key: path,
                value: out var value)
                ? value
                : default;

            if (result == default)
            {
                var file = Path.GetFileNameWithoutExtension(path);

                result = new Track(
                    path: path,
                    file: file)
                {
                    Info = file
                };

                tracks.TryAdd(
                    key: path,
                    value: result);
            }
        }

        return result;
    }

    // Takes the most important queued track, the order of the branches is the priority
    private void ProcessNext()
    {
        if (!activeUpdates.IsEmpty
            && activeUpdates.TryDequeue(out var activeUpdate))
        {
            UpdateTrack(activeUpdate);
        }
        else if (!activeRenders.IsEmpty
            && activeRenders.TryDequeue(out var activeRender))
        {
            RenderTrack(activeRender);
        }
        else if (!loadedUpdates.IsEmpty
            && loadedUpdates.TryDequeue(out var loadedUpdate))
        {
            UpdateTrack(loadedUpdate);
        }
        else if (!loadedTrims.IsEmpty
            && loadedTrims.TryDequeue(out var loadedTrim))
        {
            TrimTrack(loadedTrim);
        }
        else if (!otherUpdates.IsEmpty
            && otherUpdates.TryDequeue(out var otherUpdate))
        {
            UpdateTrack(otherUpdate);
        }
        else if (!loadedRenders.IsEmpty
            && loadedRenders.TryDequeue(out var loadedRender))
        {
            RenderTrack(loadedRender);
        }
        else if (!otherTrims.IsEmpty
            && otherTrims.TryDequeue(out var otherTrim))
        {
            TrimTrack(otherTrim);
        }
    }

    // Plain m3u files are often saved in the ANSI code page, which the playlist reader of ATL takes as UTF-8
    // (umlauts get lost) and it returns the header line as an entry. So these files are read here.
    private IEnumerable<string> ReadPlaylistEntries(string playlistPath)
    {
        var extension = Path.GetExtension(playlistPath);

        if (string.Equals(extension, ".m3u", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".m3u8", StringComparison.OrdinalIgnoreCase))
        {
            var bytes = File.ReadAllBytes(playlistPath);

            var text = DecodePlaylist(bytes);

            return text
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Trim())
                .Where(l => l.Length > 0 && !l.StartsWith('#')).ToArray();
        }

        return playlistIOFactory.GetPlaylistIO(playlistPath).FilePaths;
    }

    private void RenderTrack(Track track)
    {
        if (track?.IsRendered == false)
        {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();

            track.Render();

            Log.Debug($"Wave rendered in {System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds:F0} ms, bitmap {(track.Bitmap != default ? "created" : "MISSING")}: {track.Path}");

            if (track.Bitmap != default)
            {
                eventAggregator.GetEvent<TrackUpdatedEvent>().Publish(track);
            }
        }
    }

    private void ShapeTracks(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                // Sleeps until a track was enqueued, one count stands for one queued track
                pending.Wait(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            try
            {
                ProcessNext();
            }
            catch (Exception exception)
            {
                // A failing track must not end the worker for all later tracks
                Log.Error("Shaping a track failed.", exception);
            }
        }
    }

    private void TrimTrack(Track track)
    {
        if (track?.IsTrimmed == false)
        {
            var currentDuration = track.Duration;

            var trimVolume = settingsService.Contents.Options.TrimVolumePercentage
                / (float)Constants.OptionsPercentageMax;
            var trimRearPortion = settingsService.Contents.Options.TrimRearPercentage
                / Constants.OptionsPercentageMax;

            track.Trim(
                cueVolume: trimVolume,
                trimRearPortion: trimRearPortion);

            if (track.Duration != currentDuration)
            {
                eventAggregator.GetEvent<TrackUpdatedEvent>().Publish(track);
            }
        }
    }

    private void UpdateTrack(Track track)
    {
        if (track?.IsUpdated == false)
        {
            var hashCode = track.GetHashCode();

            track.Update();

            if (track.GetHashCode() != hashCode)
            {
                eventAggregator.GetEvent<TrackUpdatedEvent>().Publish(track);
            }
        }
    }

    #endregion Private Methods
}
