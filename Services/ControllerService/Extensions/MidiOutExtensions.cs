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

            midiOut.Send(((status | channel) << 16) | (key.Number << 8) | colorValue);
        }
    }

    #endregion Public Methods
}
