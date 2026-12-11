using SportDJ.Commons.Events.Aggregation;

namespace SportDJ.Commons.Events;

public class SettingsLoadedEvent<T>
    : PubSubEvent
    where T : class
{ }