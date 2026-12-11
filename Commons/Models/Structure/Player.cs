using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Xml.Serialization;
using SportDJ.Commons.Enums;
using SportDJ.Commons.Interfaces;
using SportDJ.Commons.Models.Interfaces;
using SportDJ.Commons.Models.Records;

namespace SportDJ.Commons.Models.Structure;

public class Player
    : Cell, INameable, IKeyable
{
    #region Public Properties

    [DefaultValue(PlayerColorType.None)]
    [XmlAttribute]
    public PlayerColorType Color { get; set; }

    [XmlIgnore]
    public override int Columns => 1;

    [Obsolete("Use IsOverlay instead.")]
    [XmlAttribute(AttributeName = "IsForeground")]
    public bool IsForeground
    {
        get => default;
        set => IsOverlay = value;
    }

    [XmlAttribute]
    public bool IsLoop { get; set; }

    [XmlAttribute]
    public bool IsOverlay { get; set; }

    // The key of the controller in use, taken from Keys
    [XmlIgnore]
    public Key Key { get; set; }

    [XmlAttribute]
    public string? KeyCode { get; set; }

    // Only read, so files from the time of one key per player still load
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

    [XmlArray(Order = 2)]
    [XmlArrayItem(ElementName = "Path")]
    public List<string> Paths { get; set; } = [];

    [XmlIgnore]
    public IPlayerService? PlayerService { get; set; }

    [XmlAttribute]
    public bool ResetPosition { get; set; }

    [XmlIgnore]
    public override int Rows => 1;

    [XmlIgnore]
    public IStackService? StackService { get; set; }

    #endregion Public Properties

    #region Public Methods

    [SuppressMessage("Performance", "CA1822", Justification = "XmlSerializer convention.")]
    public bool ShouldSerializeIsForeground() => false;

    [SuppressMessage("Performance", "CA1822", Justification = "XmlSerializer convention.")]
    public bool ShouldSerializeKeyLegacy() => false;

    // Players without a MIDI key do not write an empty list
    public bool ShouldSerializeKeys() => Keys?.Count > 0;

    #endregion Public Methods
}
