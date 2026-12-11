using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Models.Structure;

namespace SportDJ.Commons.Events;

/// <summary>
/// A tab was added to a group by the user. Published after the grid update.
/// </summary>
public class TabAddedEvent
    : PubSubEvent<Grid>
{ }