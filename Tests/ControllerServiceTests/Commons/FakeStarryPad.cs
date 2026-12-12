using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SportDJ.Services.ControllerService.Leds;

namespace SportDJ.Tests.ControllerServiceTests;

/// <summary>
/// Behaves like a StarryPad as far as the driver needs it: it answers the dump request and the handshake and takes
/// over the configuration only if all 13 blocks arrive in one run.
/// </summary>
internal sealed class FakeStarryPad
{
    #region Private Fields

    private const int AllBlocks = (1 << StarryPadProtocol.BlockCount) - 1;

    private readonly Lock gate = new();
    private readonly byte[][] pending = new byte[StarryPadProtocol.BlockCount][];
    private readonly SemaphoreSlim written = new(0);

    private byte[][] blocks = StarryPadConfigs.CreateFactory();
    private int pendingMask;
    private int writes;

    #endregion Private Fields

    #region Public Properties

    public byte[][] Blocks
    {
        get
        {
            lock (gate)
            {
                return StarryPadProtocol.Clone(blocks);
            }
        }
    }

    public StarryPadLedDriver? Driver { get; set; }

    public int Writes => Volatile.Read(ref writes);

    #endregion Public Properties

    #region Public Methods

    /// <summary>
    /// The device receives a message of the driver.
    /// </summary>
    public void Receive(byte[] message)
    {
        if (message.SequenceEqual(StarryPadProtocol.BuildDumpRequest()))
        {
            var current = Blocks;

            for (var id = 1; id <= current.Length; id++)
            {
                Driver?.OnSysex(StarryPadProtocol.BuildBlock(id, current[id - 1]));
            }
        }
        else if (StarryPadProtocol.TryParseBlock(
            message: message,
            id: out var id,
            data: out var data))
        {
            Take(id, data);
        }
        else if (message.Length == 7
            && message[3] == 0x05)
        {
            var (x, y) = StarryPadProtocol.GetHandshakeReply(message[4], message[5]);

            Driver?.OnSysex(StarryPadProtocol.BuildHandshakeReply(x, y));
        }
    }

    public void SetColor(PadPosition pad, bool isHit, int value)
    {
        lock (gate)
        {
            StarryPadProtocol.SetColor(
                blocks: blocks,
                pad: pad,
                isHit: isHit,
                value: value);
        }
    }

    public Task<bool> WaitForWriteAsync(TimeSpan timeout)
    {
        return written.WaitAsync(timeout);
    }

    #endregion Public Methods

    #region Private Methods

    private void Take(int id, byte[] data)
    {
        lock (gate)
        {
            pending[id - 1] = data;
            pendingMask |= 1 << (id - 1);

            if (id == StarryPadProtocol.BlockCount)
            {
                if (pendingMask == AllBlocks)
                {
                    blocks = StarryPadProtocol.Clone(pending);

                    Interlocked.Increment(ref writes);

                    written.Release();
                }

                pendingMask = 0;
            }
        }
    }

    #endregion Private Methods
}
