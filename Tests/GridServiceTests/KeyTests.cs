using SportDJ.Commons.Enums;
using SportDJ.Commons.Models.Records;
using SportDJ.Commons.Models.Structure;
using Xunit;

namespace SportDJ.Tests.GridServiceTests;

public class KeyTests
{
    #region Private Fields

    private const string ControllerA = "Pad A";
    private const string ControllerB = "Pad B";

    private static readonly Key keyA = new(KeyType.Note, 1, 36);
    private static readonly Key keyB = new(KeyType.Note, 1, 40);

    #endregion Private Fields

    #region Public Methods

    [Fact]
    public void ControllerUpdated_ControllerWithoutKey_ClearsKey()
    {
        var tab = CreateTab(
            new ControllerKey { Controller = ControllerA, Key = keyA });

        var context = CreateContext(tab, ControllerA);

        context.SwitchController(ControllerB);

        Assert.Equal(default(Key), tab.Key);
        Assert.Single(tab.Keys);
    }

    [Fact]
    public void ControllerUpdated_StoredKeys_FollowTheController()
    {
        var tab = CreateTab(
            new ControllerKey { Controller = ControllerA, Key = keyA },
            new ControllerKey { Controller = ControllerB, Key = keyB });

        var context = CreateContext(tab, ControllerA);

        Assert.Equal(keyA, tab.Key);

        context.SwitchController(ControllerB);

        Assert.Equal(keyB, tab.Key);

        context.SwitchController(ControllerA);

        Assert.Equal(keyA, tab.Key);
    }

    [Fact]
    public void Load_KeyWithoutController_IsTakenOverByFirstController()
    {
        var tab = CreateTab(
            new ControllerKey { Key = keyA });

        var context = CreateContext(tab, ControllerA);

        Assert.Equal(keyA, tab.Key);
        Assert.Equal(ControllerA, Assert.Single(tab.Keys).Controller);

        context.SwitchController(ControllerB);

        Assert.Equal(default(Key), tab.Key);
    }

    #endregion Public Methods

    #region Private Methods

    private static ServiceContext CreateContext(Grid tab, string controllerId)
    {
        var group = TestHelper.CreateGroup(0, 0, tab);

        return new ServiceContext(
            grid: TestHelper.CreateGrid(group),
            controllerId: controllerId);
    }

    private static Grid CreateTab(params ControllerKey[] keys)
    {
        var result = TestHelper.CreateTab("Tab", TestHelper.CreatePlayer("Player", 0, 0));

        result.Keys.AddRange(keys);

        return result;
    }

    #endregion Private Methods
}
