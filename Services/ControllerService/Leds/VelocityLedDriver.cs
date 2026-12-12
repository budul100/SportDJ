using System.Collections.Generic;
using NAudio.Midi;
using SportDJ.Commons.Enums;
using SportDJ.Commons.Models.Records;
using SportDJ.Services.ControllerService.Extensions;

namespace SportDJ.Services.ControllerService.Leds;

/// <summary>
/// For controllers which light a key by a Note On or Control Change, where the color is the velocity or the value
/// (Launchpad, APC and many more). The values per color come from the profile.
/// </summary>
internal sealed class VelocityLedDriver(MidiOut? midiOut, IReadOnlyDictionary<PlayerColorType, int> colors)
    : LedDriver
{
    #region Public Methods

    public override void Colorize(Key key, PlayerColorType colorType)
    {
        // Colors without an entry do not touch the LED
        if (colors.TryGetValue(
            key: colorType,
            value: out var colorValue))
        {
            midiOut?.SendColor(
                key: key,
                colorValue: colorValue);
        }
    }

    #endregion Public Methods
}
