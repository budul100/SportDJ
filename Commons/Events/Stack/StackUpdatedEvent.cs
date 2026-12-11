using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Models.Structure;

namespace SportDJ.Commons.Events;

public class StackUpdatedEvent
    : PubSubEvent<Player>
{ }