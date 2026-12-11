using System;
using System.IO;
using Moq;
using SportDJ.Commons.Events;
using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Interfaces;
using SportDJ.Commons.Models.Settings;

namespace SportDJ.Tests.TrackServiceTests;

public abstract class Base
{
    #region Private Fields

    private readonly Mock<IEventAggregator> eventAggregator = new();
    private readonly Mock<IStorageService<Set>> settingsService = new();

    #endregion Private Fields

    #region Protected Constructors

    protected Base()
    {
        var set = new Set
        {
            Options = new Options
            {
                TrimRearPercentage = 50,
                TrimVolumePercentage = 30,
            },
        };

        settingsService
            .Setup(m => m.Contents)
            .Returns(set);

        var signalUpdatedEvent = new Mock<SignalUpdatedEvent>();
        eventAggregator
            .Setup(m => m.GetEvent<SignalUpdatedEvent>())
            .Returns(signalUpdatedEvent.Object);

        var entryUpdatedEvent = new Mock<EntryUpdatedEvent>();
        eventAggregator
            .Setup(m => m.GetEvent<EntryUpdatedEvent>())
            .Returns(entryUpdatedEvent.Object);

        var trackUpdatedEvent = new Mock<TrackUpdatedEvent>();
        eventAggregator
            .Setup(m => m.GetEvent<TrackUpdatedEvent>())
            .Returns(trackUpdatedEvent.Object);
    }

    #endregion Protected Constructors

    #region Protected Properties

    // The samples lie in the Tests folder, four levels above the output folder (bin, Debug, net10.0, project folder)
    protected static string SamplesPath { get; } = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "Samples"));

    #endregion Protected Properties

    #region Protected Methods

    protected Services.TrackService.Service CreateTrackService()
    {
        return new Services.TrackService.Service(
            eventAggregator: eventAggregator.Object,
            settingsService: settingsService.Object);
    }

    #endregion Protected Methods
}