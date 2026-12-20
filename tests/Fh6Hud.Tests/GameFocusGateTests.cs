using Fh6Hud;

namespace Fh6Hud.Tests;

public class GameFocusGateTests
{
    [Fact]
    public void StartsVisible()
    {
        Assert.True(new GameFocusGate().Visible);
    }

    [Theory]
    [InlineData(ForegroundOwner.Game, true, true)]
    [InlineData(ForegroundOwner.Hud, true, true)]
    [InlineData(ForegroundOwner.Other, true, false)]
    [InlineData(ForegroundOwner.Other, false, true)] // game not running: status panel stays reachable
    public void Update_DecidesFromForegroundOwner(ForegroundOwner owner, bool gameRunning, bool expected)
    {
        var gate = new GameFocusGate();

        gate.Update(enabled: true, owner, gameRunning);

        Assert.Equal(expected, gate.Visible);
    }

    [Fact]
    public void Update_Disabled_AlwaysVisible()
    {
        var gate = new GameFocusGate();

        gate.Update(enabled: false, ForegroundOwner.Other, gameRunning: true);

        Assert.True(gate.Visible);
    }

    [Fact]
    public void Update_UnknownForeground_KeepsLastDecision()
    {
        var gate = new GameFocusGate();
        gate.Update(enabled: true, ForegroundOwner.Other, gameRunning: true);

        bool changed = gate.Update(enabled: true, ForegroundOwner.Unknown, gameRunning: true);

        Assert.False(changed);
        Assert.False(gate.Visible);
    }

    [Fact]
    public void Update_ReportsChangeOnlyOnTransitions()
    {
        var gate = new GameFocusGate();

        Assert.False(gate.Update(enabled: true, ForegroundOwner.Game, gameRunning: true));
        Assert.True(gate.Update(enabled: true, ForegroundOwner.Other, gameRunning: true));
        Assert.False(gate.Update(enabled: true, ForegroundOwner.Other, gameRunning: true));
        Assert.True(gate.Update(enabled: true, ForegroundOwner.Game, gameRunning: true));
    }

    [Fact]
    public void ShouldSample_ThrottlesToSampleInterval()
    {
        var gate = new GameFocusGate();

        Assert.True(gate.ShouldSample(10.0));
        Assert.False(gate.ShouldSample(10.0 + (GameFocusGate.SampleIntervalSeconds / 2)));
        Assert.True(gate.ShouldSample(10.0 + GameFocusGate.SampleIntervalSeconds));
    }

    [Theory]
    [InlineData("ForzaHorizon6", true)]
    [InlineData("forzahorizon6", true)]
    [InlineData("ForzaHorizon6.exe", true)]
    [InlineData("ForzaHorizon5", false)]
    [InlineData("explorer", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsGameProcess_MatchesConfiguredNamesIgnoringCaseAndExe(string? name, bool expected)
    {
        Assert.Equal(expected, GameFocusGate.IsGameProcess(name, ["ForzaHorizon6"]));
    }
}
