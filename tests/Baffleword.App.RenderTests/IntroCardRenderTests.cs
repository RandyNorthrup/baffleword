// <copyright file="IntroCardRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Converters;
using Baffleword.App.Effects;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Avalonia;
using Baffleword.Fx.Engine;
using Xunit;

/// <summary>
/// On screen: the intro card closes with the keyboard as with the pointer (Enter presses its button; Escape
/// closes it and never reaches the pause menu, which the next Escape opens once no card shows), and its preview plays
/// the tile's sheet on the screen's clock, holding one still frame under reduced motion. Its readability and fit in
/// Verdant Meadow's and Glacier Peaks' looks are look gates (<see cref="LookGates.IntroCardScreen"/>).
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class IntroCardRenderTests
{
    // How far a frame's empty margin may reach over the lines above and below it.
    private const double Overhang = 6;

    [Fact(Timeout = 60_000)]
    public async Task TheCard_ClosesWithEnterAndEscape_AndItsEscapeNeverReachesThePauseMenu()
    {
        (string? First, string? AfterEnter, bool PausedByTheCard, bool StillShowing, bool ClockRan, bool PausedAfter) seen = await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage(catalog: ArcadeStage.WithSpawns(ArcadeScreenBuilds.HazardSpawns)) { IntroCards = new StageIntroCardStore() };
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    RenderHost.Pump(4);
                    string? first = game.Intro?.Name;
                    Press(window, Key.Enter, PhysicalKey.Enter);
                    string? afterEnter = game.Intro?.Name;
                    Press(window, Key.Escape, PhysicalKey.Escape);
                    (bool paused, bool showing) = (game.IsPaused, game.IsIntroShowing);
                    stage.PlayFor(game, TimeSpan.FromSeconds(1));
                    bool ran = game.Session!.Timer.Elapsed > TimeSpan.Zero;
                    Press(window, Key.Escape, PhysicalKey.Escape);
                    return (first, afterEnter, paused, showing, ran, game.IsPaused);
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        seen.First.Should().Be("Frozen Tile");
        seen.AfterEnter.Should().Be("Overgrown Tile", "Enter pressed the card's button");
        seen.PausedByTheCard.Should().BeFalse("the card took the Escape");
        seen.StillShowing.Should().BeFalse("Escape closed the last card");
        seen.ClockRan.Should().BeTrue("the clock starts once the last card closes");
        seen.PausedAfter.Should().BeTrue("with no card showing, Escape pauses as before");
    }

    [Theory(Timeout = 60_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ThePreview_PlaysOnTheScreensClock_OrHoldsAStillFrame_UnderReducedMotion(bool reducedMotion)
    {
        (bool Holds, int? First, int? Later) frames = await RenderHost.Session.Dispatch(
            () =>
            {
                var clock = new SteppedClock();
                var stage = new ArcadeStage(catalog: ArcadeStage.WithSpawns(ArcadeScreenBuilds.HazardSpawns)) { IntroCards = new StageIntroCardStore() };
                stage.Effects.SetReducedMotion(reducedMotion);
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                FxLayer.SetTimeProvider(view, clock);
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 1280, 800);
                try
                {
                    RenderHost.Pump(4);
                    ArcadeSheetView preview = RenderHost.Find<ArcadeSheetView>(view, sheet => sheet.Name == "Preview");
                    SpriteSheetPlayer player = RenderHost.Find<SpriteSheetPlayer>(preview);
                    int? first = player.Diagnostics.LastFrame;
                    for (int i = 0; i < 12; i++)
                    {
                        clock.Advance(TimeSpan.FromMilliseconds(50));
                        RenderHost.Pump(1);
                    }

                    RenderHost.SaveCapture(window, $"arcade/intro-card-preview-{(reducedMotion ? "reduced-motion" : "playing")}.png");
                    return (player.Diagnostics.HoldsSheet && preview.Sheet?.Manifest.Name == "ice_shatter", first, player.Diagnostics.LastFrame);
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        frames.Holds.Should().BeTrue("the Frozen tile's card previews the ice's shatter");
        frames.First.Should().NotBeNull("the preview drew a frame");
        if (reducedMotion)
        {
            frames.Later.Should().Be(frames.First, "under reduced motion the preview holds one still frame");
        }
        else
        {
            frames.Later.Should().NotBe(frames.First, "the preview plays on the screen's clock");
        }
    }

    // Boss and sky art is drawn many tiles wide on the board. On a card it is shown whole, and like every tile's art it
    // stays in the space the card gives it, clear of the name above it and the text below.
    [Fact(Timeout = 180_000)]
    public async Task EveryCardsArt_IsLoadedByItsLevel_AndStaysBetweenTheNameAndTheText()
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                foreach (IntroCard card in IntroCardCatalog.Default.Cards)
                {
                    var shown = new IntroCardViewModel(card, 1, 1, () => { });
                    if (shown.PreviewIcon is { } icon)
                    {
                        if (ArcadeIconConverter.Load(icon) is null)
                        {
                            found.Add($"{card.Id}: there is no icon {icon}");
                        }

                        continue;
                    }

                    if (shown.Demo is not null)
                    {
                        continue;
                    }

                    // The packs a level with this mechanic takes before its cards show.
                    string[] sheets = [.. ArcadeTileArt.SheetsFor([card.Id]), .. BossArt.For(card.Id)?.Sheets ?? []];
                    using SpritePackLease packs = ArcadeStage.Sprites.Acquire(ArcadeStage.Sprites.PacksFor(sheets), out _);
                    var view = new IntroCardView { DataContext = shown };
                    ArcadeScope.SetSprites(view, ArcadeStage.Sprites);
                    Window window = RenderHost.Show(view, ThemeVariant.Light, 800, 600);
                    try
                    {
                        RenderHost.Pump(4);
                        Rect name = InWindow(RenderHost.Find<HeadingText>(view, text => text.Name == "NameText"), window);
                        Rect does = InWindow(RenderHost.Find<TextBlock>(view, text => text.Name == "DoesText"), window);
                        Rect frame = InWindow(RenderHost.Find<NineSliceFrame>(view, card => card.Name == "Card"), window);
                        Rect? art = shown.Portrait is null ? TileArt(view, window) : PortraitArt(view, window);
                        if (art is not { } drawn)
                        {
                            found.Add($"{card.Id}: its art is not loaded");
                        }
                        else if (drawn.Top < name.Bottom - Overhang || drawn.Bottom > does.Top + Overhang || drawn.Left < frame.Left || drawn.Right > frame.Right)
                        {
                            found.Add($"{card.Id}: its art at {drawn} leaves the space between {name} and {does}");
                        }

                        if (frame.Top < 0 || frame.Bottom > window.Bounds.Height)
                        {
                            found.Add($"{card.Id}: the card at {frame} doesn't fit the smallest window");
                        }
                    }
                    finally
                    {
                        window.Close();
                    }
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    private static Rect InWindow(Visual visual, Window window) =>
        new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(window) ?? Matrix.Identity);

    private static Rect? TileArt(IntroCardView view, Window window)
    {
        ArcadeSheetView preview = RenderHost.Find<ArcadeSheetView>(view, sheet => sheet.Name == "Preview");
        return preview.Sheet is null ? null : InWindow(RenderHost.Find<Panel>(view, panel => panel.Name == "PreviewTile"), window);
    }

    private static Rect? PortraitArt(IntroCardView view, Window window)
    {
        BossSprite portrait = RenderHost.Find<BossSprite>(view, sprite => sprite.Name == "Portrait");
        return portrait.LastPlacement is { } placed ? placed.Frame.Translate(InWindow(portrait, window).Position) : null;
    }

    private static void Press(Window window, Key key, PhysicalKey physical)
    {
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        window.KeyRelease(key, RawInputModifiers.None, physical, null);
        RenderHost.Pump(2);
    }
}
