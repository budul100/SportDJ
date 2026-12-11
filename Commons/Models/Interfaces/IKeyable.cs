using System.Collections.Generic;
using SportDJ.Commons.Models.Records;

namespace SportDJ.Commons.Models.Interfaces;

public interface IKeyable
{
    #region Public Properties

    /// <summary>
    /// The MIDI key of the controller in use, taken from Keys.
    /// </summary>
    Key Key { get; set; }

    string? KeyCode { get; set; }

    /// <summary>
    /// The MIDI keys, one per controller.
    /// </summary>
    List<ControllerKey> Keys { get; }

    #endregion Public Properties
}
