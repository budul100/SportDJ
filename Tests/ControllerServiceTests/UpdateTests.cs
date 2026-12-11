using Xunit;

namespace SportDJ.Tests.ControllerServiceTests;

public class UpdateTests
{
    #region Public Methods

    [Fact]
    public void Update_WithoutMidiDevice_ControllersIsNotNull()
    {
        var service = new Services.ControllerService.Service(
            eventAggregator: default,
            sessionService: default);

        service.Update();

        // Without a connected MIDI device the list is empty, which is no failure of the service
        Assert.NotNull(service.Controllers);
    }

    #endregion Public Methods
}