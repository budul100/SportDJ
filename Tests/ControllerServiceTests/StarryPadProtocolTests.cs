using System;
using SportDJ.Services.ControllerService.Leds;
using Xunit;

namespace SportDJ.Tests.ControllerServiceTests;

public class StarryPadProtocolTests
{
    #region Public Methods

    [Fact]
    public void GetHandshakeReply_DocumentedExample_ReturnsDocumentedAnswer()
    {
        var (x, y) = StarryPadProtocol.GetHandshakeReply(
            a: 0x6B,
            b: 0x75);

        Assert.Equal(0x63, x);
        Assert.Equal(0x03, y);
    }

    [Fact]
    public void GetPads_FactoryConfiguration_FindsPadsByNote()
    {
        var pads = StarryPadProtocol.GetPads(StarryPadConfigs.CreateFactory());

        Assert.Equal(48, pads.Count);
        Assert.Equal(new PadPosition(0, 0), pads[36]);
        Assert.Equal(new PadPosition(0, 15), pads[51]);
        Assert.Equal(new PadPosition(1, 0), pads[52]);
        Assert.Equal(new PadPosition(2, 15), pads[83]);
    }

    [Fact]
    public void SetColor_BankB_UsesTheEightByteOffsetOfTheIdleColors()
    {
        var blocks = StarryPadConfigs.CreateFactory();

        StarryPadProtocol.SetColor(
            blocks: blocks,
            pad: new PadPosition(1, 0),
            isHit: false,
            value: 3);

        Assert.Equal(0x03, blocks[11][8]);
        Assert.Equal(0x22, blocks[11][0]);
    }

    [Fact]
    public void SetColor_DocumentedExample_ChangesTheDocumentedBytes()
    {
        var blocks = StarryPadConfigs.CreateFactory();

        blocks[10][0] = 0x11;
        blocks[10][12] = 0x65;

        // Pad 1 of the bank A: hit green, idle blue
        StarryPadProtocol.SetColor(blocks, new PadPosition(0, 0), isHit: true, value: 2);
        StarryPadProtocol.SetColor(blocks, new PadPosition(0, 0), isHit: false, value: 3);

        Assert.Equal(0x12, blocks[10][0]);
        Assert.Equal(0x63, blocks[10][12]);
    }

    [Fact]
    public void SetColor_EvenPad_ChangesTheHighNibble()
    {
        var blocks = StarryPadConfigs.CreateFactory();

        StarryPadProtocol.SetColor(blocks, new PadPosition(0, 1), isHit: false, value: 4);

        Assert.Equal(0x40, blocks[10][12]);
        Assert.Equal(4, StarryPadProtocol.GetColor(blocks, new PadPosition(0, 1), isHit: false));
        Assert.Equal(0, StarryPadProtocol.GetColor(blocks, new PadPosition(0, 0), isHit: false));
    }

    [Fact]
    public void SetColor_OutsideOfThePalette_Throws()
    {
        var blocks = StarryPadConfigs.CreateFactory();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => StarryPadProtocol.SetColor(blocks, new PadPosition(0, 0), isHit: false, value: 8));
    }

    [Fact]
    public void TryParseBlock_BuiltBlock_RoundTripsWithAndWithoutFraming()
    {
        var data = new byte[32];

        data[5] = 0x2A;

        var message = StarryPadProtocol.BuildBlock(3, data);

        Assert.True(StarryPadProtocol.TryParseBlock(message, out var id, out var parsed));
        Assert.Equal(3, id);
        Assert.Equal(data, parsed);

        // Windows may hand the message over without the start and end byte
        Assert.True(StarryPadProtocol.TryParseBlock(message[1..^1], out id, out parsed));
        Assert.Equal(3, id);
        Assert.Equal(data, parsed);
    }

    [Fact]
    public void TryParseBlock_WrongLength_IsRejected()
    {
        var message = StarryPadProtocol.BuildBlock(3, new byte[31]);

        Assert.False(StarryPadProtocol.TryParseBlock(message, out _, out _));
    }

    [Fact]
    public void TryParseHandshakeReply_BuiltReply_IsRecognized()
    {
        var message = StarryPadProtocol.BuildHandshakeReply(0x63, 0x03);

        Assert.True(StarryPadProtocol.TryParseHandshakeReply(message, out var x, out var y));
        Assert.Equal(0x63, x);
        Assert.Equal(0x03, y);
    }

    #endregion Public Methods
}
