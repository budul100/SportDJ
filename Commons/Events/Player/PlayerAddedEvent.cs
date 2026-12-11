using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Models.Structure;

namespace SportDJ.Commons.Events;

/// <summary>
/// A player was added to the grid by the user. Published after the grid update.
/// </summary>
public class PlayerAddedEvent
    : PubSubEvent<Player>
{ }