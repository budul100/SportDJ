using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SportDJ.Commons.Enums;
using SportDJ.Commons.Logging;
using SportDJ.Commons.Models.Records;

namespace SportDJ.Services.ControllerService.Leds;

/// <summary>
/// The StarryPad does not light a pad by a Note On, the colors are part of its configuration (kept in its flash).
/// So the driver only remembers the wanted colors. A background worker reads the configuration, changes the idle
/// colors of the pads and writes it back, but only if something differs and only when the device is silent.
/// Nothing is written when the driver is disposed, so the colors stay as they were last written.
/// </summary>
internal sealed class StarryPadLedDriver
    : LedDriver
{
    #region Private Fields

    private const int ReadAttempts = 2;

    private readonly CancellationTokenSource cancellation = new();
    private readonly IReadOnlyDictionary<PlayerColorType, int> colors;
    private readonly Dictionary<int, PlayerColorType> desired = [];
    private readonly Lock gate = new();
    private readonly int? hitValue;
    private readonly Action<byte[]> send;
    private readonly SemaphoreSlim signal = new(0);
    private readonly StarryPadTimings timings;
    private readonly HashSet<int> unknownNotes = [];

    private TaskCompletionSource? dumpCompleted;
    private TaskCompletionSource<(int X, int Y)>? handshakeReplied;
    private volatile bool isDisposed;
    private volatile bool isHandshakeAnswered;
    private bool isUnreachableLogged;
    private long lastActivity;
    private byte[][] received = new byte[StarryPadProtocol.BlockCount][];
    private byte[][]? snapshot;
    private long sysexCount;
    private Task? worker;

    #endregion Private Fields

    #region Public Constructors

    /// <param name="send">Sends a complete SysEx message to the device.</param>
    /// <param name="colors">Palette entry (0 to 7) per color.</param>
    /// <param name="hitColor">Color of a pad while it is pressed, None leaves the color of the device.</param>
    /// <param name="timings">Waiting times, the default are the ones the device needs.</param>
    public StarryPadLedDriver(Action<byte[]> send, IReadOnlyDictionary<PlayerColorType, int> colors,
        PlayerColorType hitColor = PlayerColorType.None, StarryPadTimings? timings = default)
    {
        this.send = send;
        this.colors = colors;
        this.timings = timings ?? new StarryPadTimings();

        if (hitColor != PlayerColorType.None
            && colors.TryGetValue(
                key: hitColor,
                value: out var value)
            && value >= 0
            && value <= StarryPadProtocol.PaletteMax)
        {
            hitValue = value;
        }
    }

    #endregion Public Constructors

    #region Public Properties

    public override bool ReceivesSysex => true;

    #endregion Public Properties

    #region Public Methods

    public override void Colorize(Key key, PlayerColorType colorType)
    {
        if (key.Type == KeyType.Note
            && !isDisposed)
        {
            lock (gate)
            {
                desired[key.Number] = colorType;
            }

            try
            {
                signal.Release();
            }
            catch (ObjectDisposedException)
            {
                // The driver was disposed in the meantime
            }
        }
    }

    public override void OnReceived()
    {
        Interlocked.Exchange(
            location1: ref lastActivity,
            value: Environment.TickCount64);
    }

    public override void OnSysex(byte[] message)
    {
        OnReceived();

        Interlocked.Increment(
            location: ref sysexCount);

        if (StarryPadProtocol.TryParseBlock(
            message: message,
            id: out var id,
            data: out var data))
        {
            lock (gate)
            {
                // Without a pending request the block is a late one, which is ignored
                if (dumpCompleted != default)
                {
                    received[id - 1] = data;

                    if (received.All(b => b != default))
                    {
                        dumpCompleted.TrySetResult();
                    }
                }
            }
        }
        else if (StarryPadProtocol.TryParseHandshakeReply(
            message: message,
            x: out var x,
            y: out var y))
        {
            lock (gate)
            {
                handshakeReplied?.TrySetResult((x, y));
            }
        }
    }

    public override void Start()
    {
        worker ??= Task.Run(WorkAsync);
    }

    #endregion Public Methods

    #region Protected Methods

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing
            && !isDisposed)
        {
            isDisposed = true;

            // Pending changes are dropped, a write which is already running is finished
            cancellation.Cancel();

            try
            {
                worker?.Wait(timings.DisposeTimeout);
            }
            catch (AggregateException)
            {
                // Logged by the worker
            }

            signal.Dispose();
            cancellation.Dispose();
        }
    }

    #endregion Protected Methods

    #region Private Methods

    private void Apply(byte[][] target, Dictionary<int, PadPosition> pads, int note, PlayerColorType colorType)
    {
        if (!pads.TryGetValue(
            key: note,
            value: out var pad))
        {
            if (unknownNotes.Add(note))
            {
                Log.Warning($"The key {note} is no pad of the StarryPad, so its color is not set.");
            }
        }
        else if (colors.TryGetValue(
            key: colorType,
            value: out var idle)
            && idle >= 0
            && idle <= StarryPadProtocol.PaletteMax)
        {
            StarryPadProtocol.SetColor(
                blocks: target,
                pad: pad,
                isHit: false,
                value: idle);

            if (colorType != PlayerColorType.None
                && hitValue.HasValue)
            {
                // A pad which lights in the hit color would show no reaction, so it goes dark while pressed
                StarryPadProtocol.SetColor(
                    blocks: target,
                    pad: pad,
                    isHit: true,
                    value: hitValue.Value == idle
                        ? 0
                        : hitValue.Value);
            }
        }
    }

    private void DrainSignal()
    {
        while (signal.Wait(0))
        {
            // Every change since the last run is part of the next one
        }
    }

    private async Task FlushAsync(CancellationToken cancellationToken)
    {
        var current = snapshot ?? await ReadAsync(cancellationToken);

        if (current == default)
        {
            if (!isUnreachableLogged)
            {
                isUnreachableLogged = true;

                Log.Warning("The StarryPad does not send its configuration, so its colors are not set "
                    + $"(handshake answered: {isHandshakeAnswered}, SysEx messages received: {Interlocked.Read(ref sysexCount)}).");
            }

            return;
        }

        snapshot = current;

        KeyValuePair<int, PlayerColorType>[] pending;

        lock (gate)
        {
            pending = [.. desired];
        }

        var pads = StarryPadProtocol.GetPads(current);
        var target = StarryPadProtocol.Clone(current);

        foreach (var (note, colorType) in pending)
        {
            Apply(
                target: target,
                pads: pads,
                note: note,
                colorType: colorType);
        }

        // The flash of the device is only written, if a color really changes
        if (!StarryPadProtocol.AreEqual(current, target))
        {
            await WaitForQuietAsync(cancellationToken);

            snapshot = await WriteAsync(
                target: target,
                cancellationToken: cancellationToken);
        }
    }

    private async Task HandshakeAsync(CancellationToken cancellationToken)
    {
        var a = Random.Shared.Next(0x80);
        var b = Random.Shared.Next(0x80);

        var replied = new TaskCompletionSource<(int X, int Y)>(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);

        lock (gate)
        {
            handshakeReplied = replied;
        }

        send(StarryPadProtocol.BuildHandshake(a, b));

        try
        {
            var reply = await replied.Task.WaitAsync(
                timeout: timings.HandshakeTimeout,
                cancellationToken: cancellationToken);

            isHandshakeAnswered = true;

            if (reply != StarryPadProtocol.GetHandshakeReply(a, b))
            {
                Log.Warning("The StarryPad answered the handshake unexpectedly, the colors are written anyway.");
            }
        }
        catch (TimeoutException)
        {
            Log.Warning("The StarryPad did not answer the handshake.");
        }
        finally
        {
            lock (gate)
            {
                handshakeReplied = default;
            }
        }
    }

    // Asks for the complete configuration, the first request after a quiet spell may be ignored
    private async Task<byte[][]?> ReadAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < ReadAttempts; attempt++)
        {
            var completed = new TaskCompletionSource(
                creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);

            await WaitForQuietAsync(cancellationToken);

            // The device might ignore the request without a handshake before
            await HandshakeAsync(cancellationToken);

            lock (gate)
            {
                received = new byte[StarryPadProtocol.BlockCount][];
                dumpCompleted = completed;
            }

            send(StarryPadProtocol.BuildDumpRequest());

            try
            {
                await completed.Task.WaitAsync(
                    timeout: timings.DumpTimeout,
                    cancellationToken: cancellationToken);

                lock (gate)
                {
                    return StarryPadProtocol.Clone(received);
                }
            }
            catch (TimeoutException)
            {
                // Next attempt
            }
            finally
            {
                lock (gate)
                {
                    dumpCompleted = default;
                }
            }
        }

        return default;
    }

    private async Task WaitForQuietAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var silence = TimeSpan.FromMilliseconds(Environment.TickCount64 - Interlocked.Read(ref lastActivity));

            if (silence >= timings.Quiet)
            {
                return;
            }

            await Task.Delay(
                delay: timings.Quiet - silence,
                cancellationToken: cancellationToken);
        }
    }

    private async Task WorkAsync()
    {
        var cancellationToken = cancellation.Token;

        try
        {
            // The configuration is read at the start, so the first change already knows what to keep
            snapshot = await ReadAsync(cancellationToken);

            while (!cancellationToken.IsCancellationRequested)
            {
                await signal.WaitAsync(cancellationToken);

                // Colors change in bursts, e.g. all players of the grid when the controller is opened
                DrainSignal();

                await Task.Delay(
                    delay: timings.Debounce,
                    cancellationToken: cancellationToken);

                try
                {
                    await FlushAsync(cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    // The next change tries again with a fresh configuration
                    snapshot = default;

                    Log.Error("Setting the colors of the StarryPad failed.", exception);
                }
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException)
        {
            // The driver was disposed
        }
        catch (Exception exception)
        {
            Log.Error("The colors of the StarryPad are not updated anymore.", exception);
        }
    }

    // The device ignores a single block, so all blocks are written in one run. The run is not interrupted by a
    // cancellation, as a pad configuration which is only half written would be worse than a short wait.
    private async Task<byte[][]?> WriteAsync(byte[][] target, CancellationToken cancellationToken)
    {
        await HandshakeAsync(cancellationToken);

        for (var id = 1; id <= StarryPadProtocol.BlockCount; id++)
        {
            send(StarryPadProtocol.BuildBlock(id, target[id - 1]));

            await Task.Delay(
                delay: timings.BlockGap,
                cancellationToken: CancellationToken.None);
        }

        await Task.Delay(
            delay: timings.ReadBackDelay,
            cancellationToken: cancellationToken);

        // The device does not confirm a write, so the configuration is read back
        var written = await ReadAsync(cancellationToken);

        if (written != default
            && !StarryPadProtocol.AreEqual(target, written))
        {
            Log.Warning("The StarryPad did not take over all colors.");
        }

        return written;
    }

    #endregion Private Methods
}
