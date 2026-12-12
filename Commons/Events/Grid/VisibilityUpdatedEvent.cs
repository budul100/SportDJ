using SportDJ.Commons.Events.Aggregation;

namespace SportDJ.Commons.Events;

/// <summary>
/// Other tabs might be visible now, e.g. because a tab was selected or the grid changed.
/// </summary>
public class VisibilityUpdatedEvent
    : PubSubEvent
{ }
