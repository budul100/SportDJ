using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using SportDJ.Commons.Enums;
using SportDJ.Commons.Models.Records;
using SportDJ.Services.ControllerService.Leds;
using Xunit;

namespace SportDJ.Tests.ControllerServiceTests;

public class StarryPadLedDriverTests
{
    #region Private Fields

    private static readonly Dictionary<PlayerColorType, int> colors = new()
    {
        [PlayerColorType.None] = 0,
        [PlayerColorType.Red] = 1,
        [PlayerColorType.Green] = 2,
        [PlayerColorType.Blue] = 3,
        [PlayerColorType.Yellow] = 4,
        [PlayerColorType.Purple] = 5,
        [PlayerColorType.Cyan] = 6,
        [PlayerColorType.White] = 7,
    };

    private static readonly TimeSpan timeout = TimeSpan.FromSeconds(5);

    private static readonly StarryPadTimings timings = new()
    {
        BlockGap = TimeSpan.FromMilliseconds(1),
        Debounce = TimeSpan.FromMilliseconds(20),
        DisposeTimeout = TimeSpan.FromSeconds(2),
        DumpTimeout = TimeSpan.FromMilliseconds(500),
        HandshakeTimeout = TimeSpan.FromMilliseconds(200),
        Quiet = TimeSpan.Zero,
        ReadBackDelay = TimeSpan.FromMilliseconds(1),
    };

    #endregion Private Fields

    #region Public Methods

    [Fact]
    public async Task Colorize_BurstOfChanges_WritesOnce()
    {
        var pad = new FakeStarryPad();

        using var driver = Start(pad);

        driver.Colorize(Note(36), PlayerColorType.Red);
        driver.Colorize(Note(37), PlayerColorType.Green);
        driver.Colorize(Note(38), PlayerColorType.Blue);

        Assert.True(await pad.WaitForWriteAsync(timeout));

        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.Equal(1, pad.Writes);
        Assert.Equal(2, StarryPadProtocol.GetColor(pad.Blocks, new PadPosition(0, 1), isHit: false));
        Assert.Equal(3, StarryPadProtocol.GetColor(pad.Blocks, new PadPosition(0, 2), isHit: false));
    }

    [Fact]
    public async Task Colorize_ColorsAlreadyOnTheDevice_DoesNotWrite()
    {
        var pad = new FakeStarryPad();

        pad.SetColor(new PadPosition(0, 0), isHit: false, value: 1);
        pad.SetColor(new PadPosition(0, 0), isHit: true, value: 7);

        using var driver = Start(pad);

        driver.Colorize(Note(36), PlayerColorType.Red);

        await Task.Delay(400, TestContext.Current.CancellationToken);

        Assert.Equal(0, pad.Writes);
    }

    [Fact]
    public async Task Colorize_ControlKey_IsIgnored()
    {
        var pad = new FakeStarryPad();

        using var driver = Start(pad);

        driver.Colorize(new Key(KeyType.Control, 1, 36), PlayerColorType.Red);

        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.Equal(0, pad.Writes);
    }

    [Fact]
    public async Task Colorize_KeyWhichIsNoPad_DoesNotWrite()
    {
        var pad = new FakeStarryPad();

        using var driver = Start(pad);

        driver.Colorize(Note(10), PlayerColorType.Red);

        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.Equal(0, pad.Writes);
    }

    [Fact]
    public async Task Colorize_None_ClearsTheIdleColorAndKeepsTheHitColor()
    {
        var pad = new FakeStarryPad();

        pad.SetColor(new PadPosition(0, 0), isHit: false, value: 5);

        using var driver = Start(pad);

        driver.Colorize(Note(36), PlayerColorType.None);

        Assert.True(await pad.WaitForWriteAsync(timeout));

        Assert.Equal(0, StarryPadProtocol.GetColor(pad.Blocks, new PadPosition(0, 0), isHit: false));
        Assert.Equal(1, StarryPadProtocol.GetColor(pad.Blocks, new PadPosition(0, 0), isHit: true));
    }

    [Fact]
    public async Task Colorize_PadOfAnotherBank_ChangesThatBank()
    {
        var pad = new FakeStarryPad();

        using var driver = Start(pad);

        driver.Colorize(Note(52), PlayerColorType.Green);

        Assert.True(await pad.WaitForWriteAsync(timeout));

        Assert.Equal(2, StarryPadProtocol.GetColor(pad.Blocks, new PadPosition(1, 0), isHit: false));
        Assert.Equal(7, StarryPadProtocol.GetColor(pad.Blocks, new PadPosition(1, 0), isHit: true));
        Assert.Equal(0, StarryPadProtocol.GetColor(pad.Blocks, new PadPosition(0, 0), isHit: false));
    }

    [Fact]
    public async Task Colorize_Red_ChangesNothingButTheColorBlock()
    {
        var pad = new FakeStarryPad();
        var before = pad.Blocks;

        using var driver = Start(pad);

        driver.Colorize(Note(36), PlayerColorType.Red);

        Assert.True(await pad.WaitForWriteAsync(timeout));

        var after = pad.Blocks;

        for (var index = 0; index < before.Length; index++)
        {
            // Block 11 holds the colors of the bank A
            Assert.Equal(index != 10, before[index].AsSpan().SequenceEqual(after[index]));
        }
    }

    [Fact]
    public async Task Colorize_Red_SetsIdleColorAndHitColorOfThePadOnly()
    {
        var pad = new FakeStarryPad();

        using var driver = Start(pad);

        driver.Colorize(Note(36), PlayerColorType.Red);

        Assert.True(await pad.WaitForWriteAsync(timeout));

        var blocks = pad.Blocks;

        Assert.Equal(1, StarryPadProtocol.GetColor(blocks, new PadPosition(0, 0), isHit: false));
        Assert.Equal(7, StarryPadProtocol.GetColor(blocks, new PadPosition(0, 0), isHit: true));

        // The neighbor keeps the colors of the device
        Assert.Equal(0, StarryPadProtocol.GetColor(blocks, new PadPosition(0, 1), isHit: false));
        Assert.Equal(1, StarryPadProtocol.GetColor(blocks, new PadPosition(0, 1), isHit: true));
    }

    [Fact]
    public async Task Colorize_WhiteWithWhiteAsHitColor_GoesDarkWhilePressed()
    {
        var pad = new FakeStarryPad();

        using var driver = Start(pad);

        driver.Colorize(Note(36), PlayerColorType.White);

        Assert.True(await pad.WaitForWriteAsync(timeout));

        Assert.Equal(7, StarryPadProtocol.GetColor(pad.Blocks, new PadPosition(0, 0), isHit: false));
        Assert.Equal(0, StarryPadProtocol.GetColor(pad.Blocks, new PadPosition(0, 0), isHit: true));
    }

    [Fact]
    public async Task Dispose_WithPendingChange_DoesNotWriteAndReturnsQuickly()
    {
        var pad = new FakeStarryPad();

        var slow = timings with { Debounce = TimeSpan.FromSeconds(30) };

        var driver = Start(pad, slow);

        driver.Colorize(Note(36), PlayerColorType.Red);

        // The worker has taken the change and waits
        await Task.Delay(200, TestContext.Current.CancellationToken);

        var watch = Stopwatch.StartNew();

        driver.Dispose();

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2));
        Assert.Equal(0, pad.Writes);
    }

    #endregion Public Methods

    #region Private Methods

    private static Key Note(int number) => new(KeyType.Note, 1, number);

    private static StarryPadLedDriver Start(FakeStarryPad pad, StarryPadTimings? customTimings = default)
    {
        var result = new StarryPadLedDriver(
            send: pad.Receive,
            colors: colors,
            hitColor: PlayerColorType.White,
            timings: customTimings ?? timings);

        pad.Driver = result;

        result.Start();

        return result;
    }

    #endregion Private Methods
}
