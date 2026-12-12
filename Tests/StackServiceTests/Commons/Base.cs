using System;
using System.IO;
using Moq;
using SportDJ.Commons.Events;
using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Interfaces;
using SportDJ.Commons.Models.Settings;
using SportDJ.Commons.Models.Structure;

namespace SportDJ.Tests.StackServiceTests;

public abstract class Base
    : IDisposable
{
    #region Public Fields

    // The track service serializes the analysis with static locks, so parallel test classes slow each other down
    public const string CollectionName = "StackService";

    #endregion Public Fields

    #region Private Fields

    private readonly Mock<IEventAggregator> eventAggregator = new();
    private readonly Mock<IStorageService<Session>> sessionService = new();
    private readonly Mock<IStorageService<Set>> settingsService = new();

    private Services.TrackService.Service? trackService;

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

        sessionService
            .Setup(m => m.Contents)
            .Returns(new Session());

        var signalUpdatedEvent = new Mock<SignalUpdatedEvent>();
        eventAggregator
            .Setup(m => m.GetEvent<SignalUpdatedEvent>())
            .Returns(signalUpdatedEvent.Object);

        var entryUpdatedEvent = new Mock<EntryUpdatedEvent>();
        eventAggregator
            .Setup(m => m.GetEvent<EntryUpdatedEvent>())
            .Returns(entryUpdatedEvent.Object);

        var stackResetEvent = new Mock<StackResetEvent>();
        eventAggregator
            .Setup(m => m.GetEvent<StackResetEvent>())
            .Returns(stackResetEvent.Object);

        var stackUpdatedEvent = new Mock<StackUpdatedEvent>();
        eventAggregator
            .Setup(m => m.GetEvent<StackUpdatedEvent>())
            .Returns(stackUpdatedEvent.Object);

        var trackUpdatedEvent = new Mock<TrackUpdatedEvent>();
        eventAggregator
            .Setup(m => m.GetEvent<TrackUpdatedEvent>())
            .Returns(trackUpdatedEvent.Object);

        Player = new Player
        {
            Name = "TestPlayer",
            IsOverlay = false,
            ResetPosition = true,
            Paths = [SamplesPath]
        };
    }

    #endregion Protected Constructors

    #region Protected Properties

    // The samples lie in the Tests folder, four levels above the output folder (bin, Debug, net10.0, project folder)
    protected static string SamplesPath { get; } = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "Samples"));

    protected Player Player { get; }

    #endregion Protected Properties

    #region Public Methods

    public void Dispose()
    {
        Dispose(isDisposing: true);

        GC.SuppressFinalize(this);
    }

    #endregion Public Methods

    #region Protected Methods

    protected Services.StackService.Service CreateStackService()
    {
        trackService = new Services.TrackService.Service(
            eventAggregator: eventAggregator.Object,
            settingsService: settingsService.Object);

        return new Services.StackService.Service(
            eventAggregator: eventAggregator.Object,
            sessionService: sessionService.Object,
            trackService: trackService);
    }

    protected virtual void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            // Stops the worker of the track service, otherwise it keeps analyzing the samples during the next tests
            trackService?.Dispose();
        }
    }

    #endregion Protected Methods
}
