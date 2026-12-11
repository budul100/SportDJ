using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Xml.Serialization;
using SportDJ.Commons.Models.Interfaces;
using SportDJ.Commons.Models.Records;

namespace SportDJ.Commons.Models.Structure;

public class Grid
    : INameable, IKeyable
{
    #region Public Properties

    [XmlArray(Order = 2)]
    public List<Cell> Cells { get; set; } = [];

    [XmlIgnore]
    public int Columns { get; set; }

    [XmlIgnore]
    public Group? Group { get; set; }

    /// <summary>
    /// The MIDI key of the controller in use, which selects the tab. It is taken from Keys.
    /// </summary>
    [XmlIgnore]
    public Key Key { get; set; }

    [XmlAttribute]
    public string? KeyCode { get; set; }

    // Only read, so files from the time of one key per tab still load
    [Obsolete("Use Keys instead.")]
    [XmlElement(ElementName = "Key", Order = 0)]
    public Key KeyLegacy
    {
        get => default;
        set
        {
            if (value != default)
            {
                Keys.Add(new ControllerKey { Key = value });
            }
        }
    }

    // Stored per controller, so a changed controller finds its own keys again
    [XmlArray(Order = 1)]
    [XmlArrayItem(ElementName = "Assignment")]
    public List<ControllerKey> Keys { get; set; } = [];

    [XmlAttribute]
    public string? Name { get; set; }

    [XmlIgnore]
    public int Rows { get; set; }

    #endregion Public Properties

    #region Public Methods

    [SuppressMessage("Performance", "CA1822", Justification = "XmlSerializer convention.")]
    public bool ShouldSerializeKeyLegacy() => false;

    // Tabs without a MIDI key do not write an empty list
    public bool ShouldSerializeKeys() => Keys?.Count > 0;

    #endregion Public Methods
}
