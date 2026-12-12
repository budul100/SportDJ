using System.Xml.Serialization;
using SportDJ.Commons.Enums;

namespace SportDJ.Services.ControllerService.Records;

public record LedSettings
{
    #region Public Properties

    /// <summary>
    /// Without a driver the colors are sent as velocity of a Note On.
    /// </summary>
    [XmlAttribute(AttributeName = "driver")]
    public LedDriverType Driver { get; init; }

    /// <summary>
    /// Only for drivers of controllers which have a second color while a key is pressed: this color is set for
    /// it. None leaves the color of the device as it is.
    /// </summary>
    [XmlAttribute(AttributeName = "hitColor")]
    public PlayerColorType HitColor { get; init; }

    #endregion Public Properties
}
