using System;
using SportDJ.Commons.Enums;
using SportDJ.Commons.Models.Records;

namespace SportDJ.Services.ControllerService.Leds;

/// <summary>
/// Brings a color onto the LED of a key. How that works depends on the hardware: most controllers light a key
/// by a Note On, others keep the colors in a configuration which has to be written to the device.
/// </summary>
internal abstract class LedDriver
    : IDisposable
{
    #region Public Properties

    /// <summary>
    /// The driver needs the SysEx messages of the controller, so the input has to create buffers for them.
    /// </summary>
    public virtual bool ReceivesSysex => false;

    #endregion Public Properties

    #region Public Methods

    /// <summary>
    /// Lights the key in the given color, as far as the hardware can show it.
    /// </summary>
    public abstract void Colorize(Key key, PlayerColorType colorType);

    public void Dispose()
    {
        Dispose(
            isDisposing: true);

        GC.SuppressFinalize(
            obj: this);
    }

    /// <summary>
    /// Called for every message of the controller, so a driver knows when the controller is busy.
    /// </summary>
    public virtual void OnReceived()
    { }

    /// <summary>
    /// Called for every SysEx message of the controller, if <see cref="ReceivesSysex"/> is set.
    /// </summary>
    public virtual void OnSysex(byte[] message)
    { }

    /// <summary>
    /// Called when the input of the controller is running.
    /// </summary>
    public virtual void Start()
    { }

    #endregion Public Methods

    #region Protected Methods

    protected virtual void Dispose(bool isDisposing)
    { }

    #endregion Protected Methods
}
