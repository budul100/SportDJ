using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Models.Structure;

namespace SportDJ.Commons.Events;

public class PlayerInitializedEvent
    : PubSubEvent<Player>
{ }