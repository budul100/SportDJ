namespace SportDJ.Services.ControllerService.Records;

/// <summary>
/// The way a controller takes colors for its keys.
/// </summary>
public enum LedDriverType
{
    /// <summary>
    /// Note On or Control Change with the color as velocity or value, the values come from the colors of the profile.
    /// </summary>
    Velocity,

    /// <summary>
    /// Donner StarryPad: the colors are part of the configuration of the device, which is changed by SysEx.
    /// The values of the colors of the profile are the entries of its palette (0 to 7).
    /// </summary>
    StarryPad,
}
