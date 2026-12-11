using System;
using SportDJ.Commons.Enums;
using SportDJ.Commons.Events.Aggregation;

namespace SportDJ.Commons.Events;

public class PanelUpdatedEvent
    : PubSubEvent<(PanelType PanelType, Type? Type)>
{ }
