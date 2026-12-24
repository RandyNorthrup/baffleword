// <copyright file="FxServiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using SkiaSharp;
using Xunit;

/// <summary>
/// The service API that view models raise effect events on, and its recording fake.
/// </summary>
public sealed class FxServiceTests
{
    [Fact]
    public void BoardLayout_Grid_PlacesTilesRowMajor()
    {
        FxBoardLayout layout = FxBoardLayout.Grid(10f, 20f, 2, 3, 50f, 4f);

        layout.Tiles.Should().HaveCount(6);
        layout.Tiles[0].Should().Be(new FxRect(10f, 20f, 50f, 50f));
        layout.Tiles[5].Should().Be(new FxRect(10f + 108f, 20f + 54f, 50f, 50f));
        layout.TileSize.Should().Be(50f);
        layout.TryGetTile(6, out _).Should().BeFalse();
        layout.TryGetTile(-1, out _).Should().BeFalse();
    }

    [Fact]
    public void TileIndices_ResolveThroughTheBoardLayout()
    {
        var service = new RecordingFxService();
        service.SetBoardLayout(FxTestScene.Board);

        service.TileSelected(5);
        service.PathUpdated([0, 1, 5]);
        service.WordAccepted([0, 1, 5], 3, 40);
        service.WordRejected([2, 99, 3]);

        service.CommandsOf<TileSelectedCommand>().Single().Tile.Should().Be(FxTestScene.Tile(5));
        service.CommandsOf<PathUpdatedCommand>().Single().Points.Should().Equal(
            FxTestScene.Tile(0).Center,
            FxTestScene.Tile(1).Center,
            FxTestScene.Tile(5).Center);
        WordAcceptedCommand accepted = service.CommandsOf<WordAcceptedCommand>().Single();
        accepted.Tiles.Should().Equal(FxTestScene.Tile(0), FxTestScene.Tile(1), FxTestScene.Tile(5));
        accepted.WordLength.Should().Be(3);
        accepted.Score.Should().Be(40);
        service.CommandsOf<WordRejectedCommand>().Single().Tiles.Should().Equal(FxTestScene.Tile(2), FxTestScene.Tile(3));
    }

    [Fact]
    public void UnknownTileIndex_IsIgnored()
    {
        var service = new RecordingFxService();
        service.SetBoardLayout(FxTestScene.Board);

        service.TileSelected(42);
        service.ScorePopped(-1, "+10");

        service.Commands.Should().BeEmpty();
    }

    [Fact]
    public void ScorePopped_ByTile_StartsAboveTheTileCentre_WithTheBoardUnit()
    {
        var service = new RecordingFxService();
        service.SetBoardLayout(FxTestScene.Board);

        service.ScorePopped(5, "+80");

        ScorePoppedCommand score = service.CommandsOf<ScorePoppedCommand>().Single();
        score.Text.Should().Be("+80");
        score.Position.X.Should().Be(FxTestScene.Tile(5).Center.X);
        score.Position.Y.Should().BeLessThan(FxTestScene.Tile(5).Center.Y);
        score.UnitSize.Should().Be(FxTestScene.TileSize);
    }

    [Fact]
    public void PointEvents_UseTheDefaultUnit_BeforeALayoutExists()
    {
        var service = new RecordingFxService();

        service.AchievementSparkle(new FxPoint(5f, 6f));
        service.PathUpdated([new FxPoint(1f, 2f)]);

        service.CommandsOf<AchievementSparkleCommand>().Single().UnitSize.Should().Be(FxService.DefaultUnitSize);
        service.CommandsOf<PathUpdatedCommand>().Single().UnitSize.Should().Be(FxService.DefaultUnitSize);
    }

    [Fact]
    public void Preferences_AreRecorded_AndReplayedToANewSink()
    {
        var service = new FxService();
        var trail = new Engine.FxTrailColors(SKColors.Navy, SKColors.Gold, SKColors.LightCyan, SKColors.White);
        service.SetQuality(FxQualityMode.Low);
        service.SetReducedMotion(true);
        service.SetTrailColors(trail);
        var sink = new ListSink();

        service.Attach(sink);

        service.IsAttached.Should().BeTrue();
        service.TrailColors.Should().Be(trail);
        sink.Commands.Should().Equal(new SetQualityCommand(FxQualityMode.Low), new SetReducedMotionCommand(true), new SetTrailColorsCommand(trail));
    }

    [Fact]
    public void EventsWithoutASink_AreDropped_AndDetachOnlyRemovesTheAttachedSink()
    {
        var service = new FxService();
        var first = new ListSink();
        var second = new ListSink();
        service.TileSelected(new FxRect(0f, 0f, 10f, 10f));

        service.Attach(first);
        service.Detach(second);
        service.Warmup();
        service.Detach(first);
        service.ClearEffects();

        first.Commands.OfType<WarmupCommand>().Should().ContainSingle();
        first.Commands.Should().NotContain(c => c is ClearEffectsCommand || c is TileSelectedCommand);
        service.IsAttached.Should().BeFalse();
    }

    [Fact]
    public void Recording_TracksPreferences_AndClears()
    {
        var service = new RecordingFxService();

        service.SetQuality(FxQualityMode.High);
        service.SetReducedMotion(true);

        service.QualityMode.Should().Be(FxQualityMode.High);
        service.ReducedMotion.Should().BeTrue();
        service.Commands.Should().HaveCount(2);
        service.Commands.Should().OnlyContain(c => !c.IsEffect);
        service.Clear();
        service.Commands.Should().BeEmpty();
    }

    [Fact]
    public void NullService_AcceptsEveryEvent()
    {
        NullFxService service = NullFxService.Instance;

        FluentActions.Invoking(() =>
        {
            service.SetBoardLayout(FxTestScene.Board);
            service.TileSelected(1);
            service.TileSelected(FxTestScene.Tile(1));
            service.PathUpdated([1, 2]);
            service.PathUpdated([new FxPoint(0f, 0f)]);
            service.WordAccepted([1, 2], 2, 5);
            service.WordAccepted([FxTestScene.Tile(1)], 2, 5);
            service.WordRejected([1]);
            service.WordRejected([FxTestScene.Tile(1)]);
            service.ScorePopped(1, "+1");
            service.ScorePopped(new FxPoint(0f, 0f), "+1");
            service.AchievementSparkle(new FxPoint(0f, 0f));
            service.SetQuality(FxQualityMode.Low);
            service.SetReducedMotion(true);
            service.SetTrailColors(null);
            service.Warmup();
            service.ClearEffects();
        }).Should().NotThrow();
    }

    [Fact]
    public void Commands_DistinguishEffectsFromControl()
    {
        new TileSelectedCommand(default).IsEffect.Should().BeTrue();
        new ScorePoppedCommand(default, "+1", 1f).IsEffect.Should().BeTrue();
        new SetReducedMotionCommand(true).IsEffect.Should().BeFalse();
        WarmupCommand.Instance.IsEffect.Should().BeFalse();
        ClearEffectsCommand.Instance.Kind.Should().Be(FxCommandKind.ClearEffects);
    }

    private sealed class ListSink : IFxCommandSink
    {
        public List<FxCommand> Commands { get; } = [];

        public void Post(FxCommand command) => Commands.Add(command);
    }
}
