using SportDJ.Services.ControllerService.Leds;

namespace SportDJ.Tests.ControllerServiceTests;

internal static class StarryPadConfigs
{
    #region Private Fields

    private static readonly int[] blockLengths = [12, 32, 32, 32, 32, 32, 32, 24, 24, 20, 20, 16, 16];
    private static readonly int[] padBlocks = [2, 4, 6];

    #endregion Private Fields

    #region Public Methods

    /// <summary>
    /// A configuration like the one of a new device: notes 36 to 83 on the pads of the banks A, B and C, hit colors red,
    /// green and blue, idle colors off.
    /// </summary>
    public static byte[][] CreateFactory()
    {
        var result = new byte[StarryPadProtocol.BlockCount][];

        for (var index = 0; index < result.Length; index++)
        {
            result[index] = new byte[blockLengths[index]];
        }

        for (var bank = 0; bank < StarryPadProtocol.BankCount; bank++)
        {
            for (var pad = 0; pad < StarryPadProtocol.PadsPerBank; pad++)
            {
                var block = result[padBlocks[bank] + (pad / 8) - 1];

                block[((pad % 8) * 4) + 1] = (byte)(36 + (bank * StarryPadProtocol.PadsPerBank) + pad);

                StarryPadProtocol.SetColor(
                    blocks: result,
                    pad: new PadPosition(bank, pad),
                    isHit: true,
                    value: bank + 1);
            }
        }

        return result;
    }

    #endregion Public Methods
}
