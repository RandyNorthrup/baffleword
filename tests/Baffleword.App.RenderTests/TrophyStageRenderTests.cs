// <copyright file="TrophyStageRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Controls;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Effects;
using Baffleword.App.Looks;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Setup;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;
using Xunit;

/// <summary>
/// The trophy stage, rendered: a big moment opens it in place of the award card, over the look's trophy
/// scene: the celebration medallion with the live score over its glow (at the look's glow opacity, turning slowly), the
/// ribbon in the look's colourway with the moment's heading, and confetti falling; reduced motion stills the glow and
/// drops the confetti, and Low thins it. The Arcade opens it for a world cleared and a new Endless best, and every other
/// result stays on its card.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class TrophyStageRenderTests
{
    [Theory(Timeout = 60_000)]
    [InlineData("casual-cafe", CelebrationColourway.Crimson)]
    [InlineData("casual-cabin", CelebrationColourway.Gold)]
    public async Task FirstPlace_OpensTheTrophyStage_OverTheLooksTrophyScene_WithTheMedallionTheScoreAndTheRibbon(string lookId, CelebrationColourway colourway)
    {
        (bool Stage, bool TrophyScene, bool ResultsScene, bool Rosette, string? Heading, string? Score, string ExpectedScore, bool Medallion, bool RibbonMatches, double Glow, double LookGlow) shown = await RenderHost.Session.Dispatch(
            () =>
            {
                HeadlessTestApp.Looks.ShowLook(lookId);
                RoundResultsViewModel results = Screens.Results(firstInTable: true);
                Window window = RenderHost.Show(new RoundResultsView { DataContext = results }, ThemeVariant.Light, 1280, 800);
                try
                {
                    TrophyStageView stage = RenderHost.Find<TrophyStageView>(window);
                    RibbonBanner ribbon = RenderHost.Find<RibbonBanner>(stage);
                    Image glow = RenderHost.Find<Image>(stage, i => i.Name == "Glow");
                    LookDefinition look = HeadlessTestApp.Looks.Current!;
                    RenderHost.SaveCapture(window, $"results/trophy-{lookId}-1280x800.png");
                    return (
                        stage.IsEffectivelyVisible,
                        RenderHost.Find<LivingScene>(window, s => s.Name == "TrophyScene").IsEffectivelyVisible,
                        RenderHost.Find<LivingScene>(window, s => s.Name == "Scene").IsEffectivelyVisible,
                        RenderHost.Find<StackPanel>(window, p => p.Name == "Rosette").IsEffectivelyVisible,
                        RenderHost.Find<TextBlock>(stage, t => t.Name == "HeadingLine").Text,
                        RenderHost.Find<HeadingText>(stage, t => t.Name == "ScoreLine").Text,
                        results.Score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture),
                        RenderHost.FindAll<Image>(stage).Any(image => image.Name != "Glow" && image.Source is not null),
                        ribbon.Art is not null && look.Celebration!.Colourway == colourway && RenderHost.Resource<RibbonArt>(LookResourceKeys.Ribbon, ThemeVariant.Light) == ribbon.Art,
                        glow.Opacity,
                        look.Celebration!.GlowOpacity);
                }
                finally
                {
                    Close(window);
                    HeadlessTestApp.Looks.Show(LookContext.Menus);
                }
            },
            TestContext.Current.CancellationToken);

        (shown.Stage, shown.TrophyScene, shown.ResultsScene).Should().Be((true, true, false), "a big moment plays over the look's trophy scene, not its results scene");
        shown.Rosette.Should().BeFalse("the ribbon takes the rosette's place");
        shown.Heading.Should().Be("New Best Score!");
        shown.Score.Should().Be(shown.ExpectedScore, "the medallion shows the live score");
        shown.Medallion.Should().BeTrue("the celebration medallion shows");
        shown.RibbonMatches.Should().BeTrue($"the ribbon is the look's {colourway} one");
        shown.Glow.Should().Be(shown.LookGlow, "the glow shows at the look's opacity");
    }

    [Fact(Timeout = 60_000)]
    public async Task AnOrdinaryRound_ShowsTheAwardCard_AndNoTrophyStage()
    {
        (bool Stage, bool Rosette, bool Confetti) shown = await RenderHost.Session.Dispatch(
            () =>
            {
                HeadlessTestApp.Looks.Show(LookContext.Round(PlayStyle.Tournament));
                Window window = RenderHost.Show(new RoundResultsView { DataContext = Screens.Results() }, ThemeVariant.Dark, 1280, 800);
                try
                {
                    return (
                        RenderHost.Find<TrophyStageView>(window).IsEffectivelyVisible,
                        RenderHost.Find<StackPanel>(window, p => p.Name == "Rosette").IsEffectivelyVisible,
                        RenderHost.Find<ConfettiFall>(window).IsEffectivelyVisible);
                }
                finally
                {
                    Close(window);
                    HeadlessTestApp.Looks.Show(LookContext.Menus);
                }
            },
            TestContext.Current.CancellationToken);

        shown.Should().Be((false, true, false), "a top-50 entry is the award card with its rosette, not a big moment");
    }

    [Theory(Timeout = 60_000)]
    [InlineData(false, FxQualityMode.High, true, ConfettiFall.FullCount)]
    [InlineData(false, FxQualityMode.Low, true, 29)]
    [InlineData(true, FxQualityMode.High, false, 0)]
    public async Task TheGlowTurns_AndTheConfettiFalls_ThinnedAtLow_AndStillUnderReducedMotion(bool reducedMotion, FxQualityMode quality, bool turns, int pieces)
    {
        (bool Turning, double Angle, int Pieces) shown = await RenderHost.Session.Dispatch(
            () =>
            {
                HeadlessTestApp.Looks.Show(LookContext.Round(PlayStyle.Casual));
                var effects = new FxService();
                effects.SetReducedMotion(reducedMotion);
                effects.SetQuality(quality);
                var clock = new SteppedClock();
                var view = new RoundResultsView { DataContext = Screens.DailyStreakResults() };
                FxScope.SetBroadcaster(view, new FxBroadcaster(effects));
                FxLayer.SetTimeProvider(view, clock);
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    clock.Advance(TimeSpan.FromSeconds(5));
                    RenderHost.Pump(6);
                    TrophyStageView stage = RenderHost.Find<TrophyStageView>(window);
                    return (stage.IsGlowTurning, stage.GlowAngle, RenderHost.Find<ConfettiFall>(window).PieceCount);
                }
                finally
                {
                    Close(window);
                    HeadlessTestApp.Looks.Show(LookContext.Menus);
                }
            },
            TestContext.Current.CancellationToken);

        shown.Turning.Should().Be(turns);
        if (turns)
        {
            shown.Angle.Should().BeApproximately(5 * 360 / TrophyStageView.SecondsPerTurn, 0.5, "the glow turns on the window's clock");
        }
        else
        {
            shown.Angle.Should().Be(0, "reduced motion keeps the glow still");
        }

        shown.Pieces.Should().Be(pieces, "Low keeps about 60% of the confetti and reduced motion none");
    }

    [Theory(Timeout = 60_000)]
    [InlineData("18i-arcade-world-cleared", "Verdant Meadow Cleared!")]
    [InlineData("18j-arcade-endless-best", "New Endless Best!")]
    public async Task TheArcade_OpensTheTrophyStage_ForAWorldClearedAndANewEndlessBest(string screenId, string heading)
    {
        (bool Stage, bool Card, string? Heading) shown = await RenderHost.Session.Dispatch(
            () =>
            {
                HeadlessTestApp.Looks.ShowLook("verdant-meadow");
                Control view = Screens.All.Single(s => s.Id == screenId).Create(ThemeVariant.Dark);
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 1280, 800);
                try
                {
                    RenderHost.SaveCapture(window, $"results/{screenId}-1280x800.png");
                    return (
                        RenderHost.Find<Grid>(window, g => g.Name == "TrophyOverlay").IsEffectivelyVisible,
                        RenderHost.Find<Grid>(window, g => g.Name == "ResultOverlay").IsEffectivelyVisible,
                        RenderHost.Find<TextBlock>(window, t => t.Name == "HeadingLine").Text);
                }
                finally
                {
                    Close(window);
                    HeadlessTestApp.Looks.Show(LookContext.Menus);
                }
            },
            TestContext.Current.CancellationToken);

        shown.Should().Be((true, false, heading));
    }

    [Theory(Timeout = 60_000)]
    [InlineData("18c-arcade-level-complete")]
    [InlineData("18g-arcade-level-failed")]
    [InlineData("18h-arcade-endless-over")]
    public async Task TheArcadesOtherResults_StayOnTheirCard(string screenId)
    {
        (bool Stage, bool Card) shown = await RenderHost.Session.Dispatch(
            () =>
            {
                HeadlessTestApp.Looks.ShowLook("verdant-meadow");
                Control view = Screens.All.Single(s => s.Id == screenId).Create(ThemeVariant.Light);
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    return (
                        RenderHost.Find<Grid>(window, g => g.Name == "TrophyOverlay").IsEffectivelyVisible,
                        RenderHost.Find<Grid>(window, g => g.Name == "ResultOverlay").IsEffectivelyVisible);
                }
                finally
                {
                    Close(window);
                    HeadlessTestApp.Looks.Show(LookContext.Menus);
                }
            },
            TestContext.Current.CancellationToken);

        shown.Should().Be((false, true));
    }

    private static void Close(Window window)
    {
        (((Control)window.Content!).DataContext as IDisposable)?.Dispose();
        window.Close();
        RenderHost.Pump(1);
    }
}
