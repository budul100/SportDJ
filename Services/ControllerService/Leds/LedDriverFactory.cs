using System.Collections.Generic;
using System.Linq;
using NAudio.Midi;
using SportDJ.Commons.Enums;
using SportDJ.Services.ControllerService.Records;

namespace SportDJ.Services.ControllerService.Leds;

internal static class LedDriverFactory
{
    #region Public Methods

    /// <summary>
    /// Creates the driver the profile asks for. Without a profile the keys keep their LEDs untouched.
    /// </summary>
    public static LedDriver Create(Profile? profile, MidiOut? midiOut)
    {
        var colors = GetColors(profile);

        if (profile?.Led?.Driver == LedDriverType.StarryPad
            && midiOut != default)
        {
            return new StarryPadLedDriver(
                send: midiOut.SendBuffer,
                colors: colors,
                hitColor: profile.Led.HitColor);
        }

        return new VelocityLedDriver(
            midiOut: midiOut,
            colors: colors);
    }

    #endregion Public Methods

    #region Private Methods

    private static Dictionary<PlayerColorType, int> GetColors(Profile? profile)
    {
        // A color which is listed twice takes the last value
        return profile?.Colors?
            .GroupBy(c => c.Name)
            .ToDictionary(g => g.Key, g => g.Last().Value) ?? [];
    }

    #endregion Private Methods
}
