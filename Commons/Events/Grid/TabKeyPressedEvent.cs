using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Models.Structure;

namespace SportDJ.Commons.Events;

/// <summary>
/// The MIDI key of a tab was pressed, the tab is supposed to be shown.
/// </summary>
public class TabKeyPressedEvent
    : PubSubEvent<Grid>
{ }