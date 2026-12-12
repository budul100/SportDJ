using System;
using System.Collections.Generic;
using System.Linq;

namespace SportDJ.Services.ControllerService.Leds;

/// <summary>
/// The SysEx protocol of the Donner StarryPad. It is not documented by the manufacturer, the knowledge is from
/// https://github.com/ingo-eichhorst/starrypad-interface (STARRYPAD-PROTOCOL.md).
/// The device keeps 13 configuration blocks. The colors of the pads are part of them, as an idle color and a hit
/// color per pad and bank, each one a nibble of a palette with 8 entries.
/// </summary>
internal static class StarryPadProtocol
{
    #region Public Fields

    public const int BankCount = 3;
    public const int BlockCount = 13;
    public const int PadsPerBank = 16;
    public const int PaletteMax = 7;

    #endregion Public Fields

    #region Private Fields

    private const byte CommandData = 0x02;
    private const byte CommandHandshake = 0x05;
    private const byte CommandHandshakeReply = 0x06;
    private const byte CommandRequestDump = 0x03;
    private const byte Family = 0x56;
    private const byte Manufacturer = 0x43;
    private const int PadEntrySize = 4;
    private const int PadNoteOffset = 1;
    private const int PadsPerBlock = 8;
    private const byte SysexEnd = 0xF7;
    private const byte SysexStart = 0xF0;

    // Length of the data of the blocks 1 to 13
    private static readonly int[] blockLengths = [12, 32, 32, 32, 32, 32, 32, 24, 24, 20, 20, 16, 16];

    // Per bank: block with the colors, the hit colors and the idle colors are 8 bytes each (4 bits per pad)
    private static readonly int[] colorBlocks = [11, 12, 13];

    private static readonly int[] hitOffsets = [0, 0, 0];
    private static readonly int[] idleOffsets = [12, 8, 8];

    // Per bank: first of the two blocks with the entries of the pads (8 pads with 4 bytes each per block)
    private static readonly int[] padBlocks = [2, 4, 6];

    #endregion Private Fields

    #region Public Methods

    public static bool AreEqual(byte[][] first, byte[][] second)
    {
        return first.Length == second.Length
            && first.Zip(second).All(p => p.First.AsSpan().SequenceEqual(p.Second));
    }

    public static byte[] BuildBlock(int id, byte[] data)
    {
        // F0 43 56 02 00 <id> <data> F7
        var result = new byte[data.Length + 7];

        result[0] = SysexStart;
        result[1] = Manufacturer;
        result[2] = Family;
        result[3] = CommandData;
        result[4] = 0x00;
        result[5] = (byte)id;

        data.CopyTo(
            array: result,
            index: 6);

        result[^1] = SysexEnd;

        return result;
    }

    public static byte[] BuildDumpRequest()
    {
        return [SysexStart, Manufacturer, Family, CommandRequestDump, 0x00, SysexEnd];
    }

    public static byte[] BuildHandshake(int a, int b)
    {
        return [SysexStart, Manufacturer, Family, CommandHandshake, (byte)(a & 0x7F), (byte)(b & 0x7F), SysexEnd];
    }

    public static byte[] BuildHandshakeReply(int x, int y)
    {
        return [SysexStart, Manufacturer, Family, CommandHandshakeReply, (byte)(x & 0x7F), (byte)(y & 0x7F), SysexEnd];
    }

    public static byte[][] Clone(byte[][] blocks)
    {
        return [.. blocks.Select(b => b.ToArray())];
    }

    public static int GetColor(byte[][] blocks, PadPosition pad, bool isHit)
    {
        var (block, index, shift) = Locate(
            pad: pad,
            isHit: isHit);

        return (blocks[block][index] >> shift) & 0x0F;
    }

    /// <summary>
    /// The answer of the device to the handshake challenge.
    /// </summary>
    public static (int X, int Y) GetHandshakeReply(int a, int b)
    {
        return (
            X: (((a + 3) * a + 10) / (b + 1)) & 0x7F,
            Y: (((b + 5) * b + 7) / (a + 2)) & 0x7F);
    }

    /// <summary>
    /// Finds the pads by their MIDI note, as it is part of the configuration of the device.
    /// </summary>
    public static Dictionary<int, PadPosition> GetPads(byte[][] blocks)
    {
        var result = new Dictionary<int, PadPosition>();

        for (var bank = 0; bank < BankCount; bank++)
        {
            for (var index = 0; index < PadsPerBank; index++)
            {
                var block = blocks[padBlocks[bank] + (index / PadsPerBlock) - 1];

                var note = block[((index % PadsPerBlock) * PadEntrySize) + PadNoteOffset];

                result.TryAdd(
                    key: note,
                    value: new PadPosition(bank, index));
            }
        }

        return result;
    }

    public static void SetColor(byte[][] blocks, PadPosition pad, bool isHit, int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, PaletteMax);

        var (block, index, shift) = Locate(
            pad: pad,
            isHit: isHit);

        blocks[block][index] = (byte)((blocks[block][index] & ~(0x0F << shift)) | (value << shift));
    }

    public static bool TryParseBlock(byte[] message, out int id, out byte[] data)
    {
        var payload = GetPayload(message);

        // 43 56 02 00 <id> <data>
        if (payload.Length >= 5
            && payload[0] == Manufacturer
            && payload[1] == Family
            && payload[2] == CommandData
            && payload[3] == 0x00
            && payload[4] >= 1
            && payload[4] <= BlockCount
            && payload.Length - 5 == blockLengths[payload[4] - 1])
        {
            id = payload[4];
            data = payload[5..].ToArray();

            return true;
        }

        id = default;
        data = [];

        return false;
    }

    public static bool TryParseHandshakeReply(byte[] message, out int x, out int y)
    {
        var payload = GetPayload(message);

        // 43 56 06 <x> <y>
        if (payload.Length == 5
            && payload[0] == Manufacturer
            && payload[1] == Family
            && payload[2] == CommandHandshakeReply)
        {
            x = payload[3];
            y = payload[4];

            return true;
        }

        x = default;
        y = default;

        return false;
    }

    #endregion Public Methods

    #region Private Methods

    // Windows hands over the message with or without the start and end byte of the SysEx
    private static ReadOnlySpan<byte> GetPayload(byte[] message)
    {
        var result = new ReadOnlySpan<byte>(message);

        if (result.Length > 0
            && result[0] == SysexStart)
        {
            result = result[1..];
        }

        if (result.Length > 0
            && result[^1] == SysexEnd)
        {
            result = result[..^1];
        }

        return result;
    }

    // Two pads share a byte, the odd one takes the low nibble
    private static (int Block, int Index, int Shift) Locate(PadPosition pad, bool isHit)
    {
        var offset = isHit
            ? hitOffsets[pad.Bank]
            : idleOffsets[pad.Bank];

        return (
            Block: colorBlocks[pad.Bank] - 1,
            Index: offset + (pad.Index >> 1),
            Shift: (pad.Index & 1) * 4);
    }

    #endregion Private Methods
}
