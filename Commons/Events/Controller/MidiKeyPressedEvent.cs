using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Models.Records;

namespace SportDJ.Commons.Events;

/// <summary>
/// A MIDI key was pressed. Each receiver decides itself, whether the key is meant for it.
/// </summary>
public class MidiKeyPressedEvent
    : PubSubEvent<Key>
{ }
