using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Models.Contents;

namespace SportDJ.Commons.Events;

public class EntryUpdatedEvent
    : PubSubEvent<Entry?>
{ }
