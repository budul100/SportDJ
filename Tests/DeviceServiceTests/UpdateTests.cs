using System.Linq;
using Moq;
using SportDJ.Commons.Events;
using SportDJ.Commons.Events.Aggregation;
using Xunit;

namespace SportDJ.Tests.DeviceServiceTests;

public class UpdateTests
{
    #region Public Methods

    // Needs at least one audio output device on the machine
    [Fact]
    public void Update_AudioDevicePresent_ListsDevices()
    {
        var devicesUpdatedEvent = new Mock<DevicesUpdatedEvent>();

        var eventAggregator = new Mock<IEventAggregator>();
        eventAggregator
            .Setup(m => m.GetEvent<DevicesUpdatedEvent>())
            .Returns(devicesUpdatedEvent.Object);

        var service = new Services.DeviceService.Windows.Service(
            eventAggregator: eventAggregator.Object);

        service.Update();

        Assert.True(service.Devices.Any());
    }

    #endregion Public Methods
}