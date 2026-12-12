using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SportDJ.Commons.Enums;
using SportDJ.Commons.Models.Records;

namespace SportDJ.Commons.Interfaces;

public interface IControllerService
    : IDisposable
{
    #region Public Properties

    Controller? Controller { get; }

    /// <summary>
    /// Identifies the controller in the settings: the name of its profile, otherwise its name without the
    /// number Windows puts in front of devices of the same name. Without an opened controller it is the one
    /// which was opened last.
    /// </summary>
    string? ControllerId { get; }

    IEnumerable<Controller> Controllers { get; }

    #endregion Public Properties

    #region Public Methods

    public void Colorize(Key key, int colorValue);

    /// <summary>
    /// Lights the key in the given color, as far as the profile of the controller defines it.
    /// </summary>
    void Colorize(Key key, PlayerColorType colorType);

    /// <summary>
    /// Takes back the color of the owner. The key shows the color of another owner or gets dark.
    /// </summary>
    void HideColor(object owner);

    Task<Key> ListenAsync(CancellationToken cancellationToken);

    void Set(string? name);

    /// <summary>
    /// Lights the key for the owner, which has one key at most. If several owners share a key, the last one wins.
    /// </summary>
    void ShowColor(object owner, Key key, PlayerColorType colorType);

    void Update();

    #endregion Public Methods
}
