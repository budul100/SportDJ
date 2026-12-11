using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Interfaces;

namespace SportDJ.Commons.Events;

public class OutputUpdatedEvent
    : PubSubEvent<IOutputService>
{ }