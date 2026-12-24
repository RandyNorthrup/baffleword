// <copyright file="FxBroadcasterTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Effects;

using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Xunit;

/// <summary>
/// The app's effect stream: one shared service fans out to the effect layers by role, replays the player's
/// preferences to every layer that joins, and each layer's engine only draws its own presets (so the trail can sit
/// beneath the letters while the bursts sit above them).
/// </summary>
public sealed class FxBroadcasterTests
{
    private static readonly FxBoardLayout _layout = FxBoardLayout.Grid(0f, 0f, 4, 4, 56f, 6f);

    private readonly FxService _service = new();
    private readonly FxBroadcaster _sut;

    public FxBroadcasterTests()
    {
        _sut = new FxBroadcaster(_service);
        _service.SetBoardLayout(_layout);
    }

    [Fact]
    public void Constructor_AttachesToTheSharedService()
    {
        _service.IsAttached.Should().BeTrue();
        ((Action)(() => _ = new FxBroadcaster(null!))).Should().Throw<ArgumentNullException>().WithParameterName("service");
    }

    [Fact]
    public void Join_ReplaysTheCurrentPreferences_AndTheTrailColours_ToTheNewMember()
    {
        var trail = new FxTrailColors(SkiaSharp.SKColors.Navy, SkiaSharp.SKColors.Gold, SkiaSharp.SKColors.LightCyan, SkiaSharp.SKColors.White);
        _service.SetQuality(FxQualityMode.Low);
        _service.SetReducedMotion(true);
        _service.SetTrailColors(trail);
        var layer = new SpySink();

        using IDisposable membership = _sut.Join(layer, FxLayerRole.BoardUnderlay);

        layer.Commands.Should().Equal(new SetQualityCommand(FxQualityMode.Low), new SetReducedMotionCommand(true), new SetTrailColorsCommand(trail));
        _sut.QualityMode.Should().Be(FxQualityMode.Low);
        _sut.ReducedMotion.Should().BeTrue();
        _sut.TrailColors.Should().Be(trail, "a board created after the look changed still draws the look's trail");
    }

    [Fact]
    public void Post_RoutesEachEffect_OnlyToTheRolesThatDrawIt()
    {
        var underlay = new SpySink();
        var overlay = new SpySink();
        var toast = new SpySink();
        using IDisposable a = _sut.Join(underlay, FxLayerRole.BoardUnderlay);
        using IDisposable b = _sut.Join(overlay, FxLayerRole.BoardOverlay);
        using IDisposable c = _sut.Join(toast, FxLayerRole.Toast);
        underlay.Commands.Clear();
        overlay.Commands.Clear();
        toast.Commands.Clear();

        _service.TileSelected(0);
        _service.PathUpdated([0, 1]);
        _service.WordAccepted([0, 1, 2], 3, 1);
        _service.ScorePopped(2, "+1");
        _service.WordRejected([4, 5, 6]);
        _service.AchievementSparkle(new FxPoint(10f, 10f));

        underlay.Kinds.Should().Equal(FxCommandKind.TileSelected, FxCommandKind.PathUpdated, FxCommandKind.WordAccepted, FxCommandKind.WordRejected);
        overlay.Kinds.Should().Equal(FxCommandKind.WordAccepted, FxCommandKind.ScorePopped, FxCommandKind.WordRejected);
        toast.Kinds.Should().Equal(FxCommandKind.AchievementSparkle);
    }

    [Fact]
    public void Post_ControlCommands_ReachEveryMember()
    {
        var board = new SpySink();
        var toast = new SpySink();
        using IDisposable a = _sut.Join(board, FxLayerRole.BoardOverlay);
        using IDisposable b = _sut.Join(toast, FxLayerRole.Toast);
        board.Commands.Clear();
        toast.Commands.Clear();

        _service.ClearEffects();
        _service.Warmup();
        _service.SetReducedMotion(true);

        FxCommandKind[] expected = [FxCommandKind.ClearEffects, FxCommandKind.Warmup, FxCommandKind.SetReducedMotion];
        board.Kinds.Should().Equal(expected);
        toast.Kinds.Should().Equal(expected);
    }

    [Fact]
    public void DisposingTheMembership_StopsDelivery()
    {
        var layer = new SpySink();
        IDisposable membership = _sut.Join(layer, FxLayerRole.BoardUnderlay);
        _sut.MemberCount.Should().Be(1);

        membership.Dispose();
        membership.Dispose();
        _service.TileSelected(0);

        _sut.MemberCount.Should().Be(0);
        layer.Kinds.Should().NotContain(FxCommandKind.TileSelected);
    }

    [Fact]
    public void Roles_HoldOnlyTheirOwnPresets()
    {
        string[] underlay =
        [
            FxPresetIds.TileSelect, FxPresetIds.PathTrail, FxPresetIds.HintPulse, FxPresetIds.HintTrail, FxPresetIds.CipherReveal,
            WeatherPresets.GoldenHourId, WeatherPresets.BlizzardId, WeatherPresets.EruptionId, WeatherPresets.ThunderstormId, WeatherPresets.FloodId,
            "weather.earthquake", "weather.tornado", "weather.heatwave", "weather.aurora", "weather.rainbow",
        ];
        FxLayerRole.BoardUnderlay.Presets.Select(p => p.Id).Should().Equal(underlay);
        FxCommandKind[] beneath = [FxCommandKind.HintPulse, FxCommandKind.HintTrail, FxCommandKind.TilesRevealed, FxCommandKind.SetAmbient];
        FxLayerRole.BoardUnderlay.Effects.Should().Contain(beneath, "hints, Cipher reveals and the weather are drawn beneath the letters");
        FxLayerRole.BoardOverlay.Effects.Should().NotContain([FxCommandKind.HintPulse, FxCommandKind.HintTrail, FxCommandKind.TilesRevealed, FxCommandKind.SetAmbient]);
        FxLayerRole.ArcadeOverlay.Effects.Should().NotContain(FxCommandKind.SetAmbient, "no weather crosses a letter");
        FxLayerRole.BoardOverlay.Presets.Select(p => p.Id).Should().Equal(FxPresetIds.WordBurst, FxPresetIds.InvalidShake, FxPresetIds.ScoreFloat);
        FxLayerRole.Toast.Presets.Select(p => p.Id).Should().Equal(FxPresetIds.AchievementSparkle);
        FxLayerRole.BoardUnderlay.CreateEngineOptions(warmupOnFirstFrame: false).WarmupOnFirstFrame.Should().BeFalse();
        FxLayerRole.BoardUnderlay.ToString().Should().Be("board-underlay");
    }

    [Fact]
    public void UnderlayEngine_DrawsTheTrailAndPops_ButNoBurst()
    {
        // An accepted word reaches the underlay only to tint its fading trail; the burst belongs to the overlay.
        using var underlay = new FxEngine(FxLayerRole.BoardUnderlay.CreateEngineOptions(warmupOnFirstFrame: false));
        underlay.Apply(new PathUpdatedCommand([_layout.Tiles[0].Center, _layout.Tiles[1].Center], 56f));
        underlay.Apply(new WordAcceptedCommand([_layout.Tiles[0], _layout.Tiles[1], _layout.Tiles[2]], 8, 11));
        underlay.Step();

        underlay.ActiveEffectCount.Should().Be(1, "only the fading trail runs");
        underlay.ParticlesSpawned.Should().Be(0, "no burst sparks or confetti beneath the letters");
        underlay.CurrentShake.IsZero.Should().BeTrue();
    }

    [Fact]
    public void OverlayEngine_DrawsTheBurst_ButNoTrail()
    {
        using var overlay = new FxEngine(FxLayerRole.BoardOverlay.CreateEngineOptions(warmupOnFirstFrame: false));
        overlay.Apply(new PathUpdatedCommand([_layout.Tiles[0].Center, _layout.Tiles[1].Center], 56f));
        overlay.Step();
        overlay.IsIdle.Should().BeTrue("the trail is drawn beneath the letters, never above them");

        overlay.Apply(new WordAcceptedCommand([_layout.Tiles[0], _layout.Tiles[1], _layout.Tiles[2]], 8, 11));
        overlay.Step();

        overlay.ParticlesSpawned.Should().BePositive();
    }

    private sealed class SpySink : IFxCommandSink
    {
        public List<FxCommand> Commands { get; } = [];

        public IEnumerable<FxCommandKind> Kinds => Commands.Select(c => c.Kind);

        public void Post(FxCommand command) => Commands.Add(command);
    }
}
