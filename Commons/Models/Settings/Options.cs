using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Runtime.Serialization;
using System.Xml.Serialization;
using SportDJ.Commons.Assets;
using SportDJ.Commons.Models.Records;

namespace SportDJ.Commons.Models.Settings;

public class Options
{
    #region Public Properties

    [Category("Fade durations")]
    [DisplayName("Fade lower (ms)")]
    [Range(Constants.OptionsFadeMin, Constants.OptionsFadeMax)]
    public int FadeOnLowerMilliseconds { get; set; } = Defaults.FadeOnLowerMilliseconds;

    [Category("Fade durations")]
    [DisplayName("Fade mix-in (ms)")]
    [Range(Constants.OptionsFadeMin, Constants.OptionsFadeMax)]
    public int FadeOnMixInMilliseconds { get; set; } = Defaults.FadeOnMixInMilliseconds;

    [Category("Fade durations")]
    [DisplayName("Fade mix-out (ms)")]
    [Range(Constants.OptionsFadeMin, Constants.OptionsFadeMax)]
    public int FadeOnMixOutMilliseconds { get; set; } = Defaults.FadeOnMixOutMilliseconds;

    [Category("Fade durations")]
    [DisplayName("Fade pause w/ effect (ms)")]
    [Range(Constants.OptionsFadeMin, Constants.OptionsFadeMax)]
    public int FadeOnPauseFilteredMilliseconds { get; set; } = Defaults.FadeOnPauseFilteredMilliseconds;

    [Category("Fade durations")]
    [DisplayName("Fade pause w/o effect (ms)")]
    [Range(Constants.OptionsFadeMin, Constants.OptionsFadeMax)]
    public int FadeOnPauseUnfilteredMilliseconds { get; set; } = Defaults.FadeOnPauseUnfilteredMilliseconds;

    [Browsable(false)]
    [IgnoreDataMember]
    public string KeyCodeOutputPause { get; set; } = Defaults.KeyCodeOutputPause;

    [Browsable(false)]
    [IgnoreDataMember]
    public string KeyCodeScreenChange { get; set; } = Defaults.KeyCodeScreenChange;

    [Browsable(false)]
    [IgnoreDataMember]
    public string KeyCodeVolumeTalk { get; set; } = Defaults.KeyCodeVolumeTalk;

    // The MIDI keys, stored per controller like the keys of players and tabs
    [Browsable(false)]
    [IgnoreDataMember]
    [XmlArray]
    [XmlArrayItem(ElementName = "Assignment")]
    public List<ControllerKey> KeysOutputPause { get; set; } = [];

    [Browsable(false)]
    [IgnoreDataMember]
    [XmlArray]
    [XmlArrayItem(ElementName = "Assignment")]
    public List<ControllerKey> KeysVolumeTalk { get; set; } = [];

    [DisplayName("Select next on pause (s)")]
    [Range(Constants.OptionsSelectionMin, Constants.OptionsSelectionMax)]
    public int? SelectNextOnPauseSeconds { get; set; } = Defaults.SelectNextOnPauseSeconds;

    [DisplayName("Select next on play (s)")]
    public int? SelectNextOnPlaySeconds { get; set; } = Defaults.SelectNextOnPlaySeconds;

    [DisplayName("Trim rear (%)")]
    [Range(Constants.OptionsPercentageMin, Constants.OptionsPercentageMax)]
    public int TrimRearPercentage { get; set; } = Defaults.TrimRearPercentage;

    [DisplayName("Cue volume for trim (%)")]
    [Range(Constants.OptionsPercentageMin, Constants.OptionsPercentageMax)]
    public int TrimVolumePercentage { get; set; } = Defaults.TrimVolumePercentage;

    #endregion Public Properties

    #region Public Methods

    // Controls without a MIDI key do not write an empty list
    public bool ShouldSerializeKeysOutputPause() => KeysOutputPause?.Count > 0;

    public bool ShouldSerializeKeysVolumeTalk() => KeysVolumeTalk?.Count > 0;

    #endregion Public Methods
}
