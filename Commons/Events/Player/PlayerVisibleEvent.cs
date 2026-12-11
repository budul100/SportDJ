using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Models.Structure;

namespace SportDJ.Commons.Events;

public class PlayerVisibleEvent
    : PubSubEvent<Player?>
{ }
