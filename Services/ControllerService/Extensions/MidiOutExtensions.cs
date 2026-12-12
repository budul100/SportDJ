using NAudio.Midi;
using SportDJ.Commons.Enums;
using SportDJ.Commons.Models.Records;

namespace SportDJ.Services.ControllerService.Extensions;

internal static class MidiOutExtensions
{
    #region Public Methods

    /// <summary>
    /// Sends a Note On with the color as velocity or a Control Change with the color as value, which is how many
    /// controllers light their keys.
    /// </summary>
    public static void SendColor(this MidiOut midiOut, Key key, int colorValue)
    {
        var status = key.Type switch
        {
            KeyType.Note => 0x90,
            KeyType.Control => 0xB0,
            _ => 0,
        };

        if (status != 0)
        {
            // NAudio channels are 1-based
            var channel = (key.Channel - 1) & 0x0F;

            // A short message is packed little endian: status byte first, then both data bytes
            midiOut.Send((status | channel) | ((key.Number & 0x7F) << 8) | ((colorValue & 0x7F) << 16));
        }
    }

    #endregion Public Methods
}
