using System.Xml.Serialization;

namespace SportDJ.Commons.Models.Records;

/// <summary>
/// The MIDI key of a player or a tab on one controller. Without a controller it is a key from the time
/// before the keys were stored per controller, the first controller which is used takes it over.
/// </summary>
public class ControllerKey
{
    #region Public Properties

    [XmlAttribute]
    public string? Controller { get; set; }

    public Key Key { get; set; }

    #endregion Public Properties
}
