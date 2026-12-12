using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Models.Records;

namespace SportDJ.Commons.Events;

/// <summary>
/// A MIDI key was released.
/// </summary>
public class MidiKeyReleasedEvent
    : PubSubEvent<Key>
{ }
