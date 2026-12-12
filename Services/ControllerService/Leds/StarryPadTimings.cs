using System;

namespace SportDJ.Services.ControllerService.Leds;

/// <summary>
/// Waiting times of the StarryPad driver. The defaults are the ones the device needs, the tests use shorter ones.
/// </summary>
internal sealed record StarryPadTimings
{
    #region Public Properties

    /// <summary>
    /// Pause between the blocks of a write.
    /// </summary>
    public TimeSpan BlockGap { get; init; } = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// Time between the last change of a color and the write, so changes in a row end up in one write.
    /// </summary>
    public TimeSpan Debounce { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// How long the dispose waits for a write which is already running.
    /// </summary>
    public TimeSpan DisposeTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long the device may take to send its complete configuration.
    /// </summary>
    public TimeSpan DumpTimeout { get; init; } = TimeSpan.FromMilliseconds(1500);

    /// <summary>
    /// How long the device may take to answer the handshake.
    /// </summary>
    public TimeSpan HandshakeTimeout { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Silence required before anything is sent, as SysEx sent while the device transmits can reboot it.
    /// </summary>
    public TimeSpan Quiet { get; init; } = TimeSpan.FromMilliseconds(1500);

    /// <summary>
    /// Pause between the last block of a write and the request of the configuration for the comparison.
    /// </summary>
    public TimeSpan ReadBackDelay { get; init; } = TimeSpan.FromMilliseconds(100);

    #endregion Public Properties
}
