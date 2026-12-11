using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Models.Structure;

namespace SportDJ.Commons.Events;

public class PlayerUpdatedEvent
    : PubSubEvent<Player>
{ }