// <copyright file="VisitorAndWardrobeRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Effects;
using Baffleword.App.Looks;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Engine;
using Xunit;

[Collection(HeadlessRenderGroup.Name)]
public sealed class VisitorAndWardrobeRenderTests
{
    // How far apart two faces' middles must be, as the straight-line distance between their colors (0 to 441).
    private const double ClearlyDifferent = 60;

    private static readonly bool[] _styleSets = [false, true];

    public static TheoryData<string> Creatures => new(RoamingCreature.All.Select(creature => creature.Id));

    public static TheoryData<string> GoldTiles => new(ArcadeCosmetic.All.Where(style => style.IsMastery).Select(style => style.Id));

    [Fact]
    public async Task TwoBankItemsStayAtReadingHeightOnAFullSizeWindow()
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage(bank: [KeyValuePair.Create("slow-mo", 1), KeyValuePair.Create("swap", 1)], catalog: ArcadeCatalog.Default);
                var slots = new LoadoutViewModel(stage.Economy, Screens.Navigation());
                slots.Initialization.GetAwaiter().GetResult();
                var view = new LoadoutView { DataContext = slots };
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 1280, 800);
                try
                {
                    var bank = view.FindControl<ItemsControl>("BankItems")!;
                    var choices = RenderHost.FindAll<Button>(bank, button => button.IsEffectivelyVisible);
                    choices.Should().HaveCount(2).And.OnlyContain(button => button.Bounds.Height >= 70 && button.Bounds.Height <= 120);
                    TextContrast.LowContrast(window).Should().BeEmpty();
                    RenderHost.SaveCapture(window, "loadout/two-tools.png");
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Theory(Timeout = 60_000)]
    [InlineData(0)]
    [InlineData(1)]
    public async Task EmptyAndSpentBanksShowReadableStatusInPlaceOfUnavailableButtons(int charges)
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage(bank: charges == 0 ? [] : [KeyValuePair.Create("slow-mo", charges)]);
                ArcadeGameView view = stage.Game();
                using var game = (ArcadeGameViewModel)view.DataContext!;
                Window window = RenderHost.Show(view, ThemeVariant.Light, 800, 600);
                try
                {
                    game.HasEquippedSlots.Should().Be(charges > 0);
                    if (charges == 1)
                    {
                        game.Slots[0].UseCommand.Execute(null);
                        RenderHost.PumpUntil(() => game.Slots[0].IsSpent, "the last Slow-mo charge to be used");
                    }

                    RenderHost.Pump(3);
                    RenderHost.FindAll<Button>(window, button => button.Classes.Contains("slot") && button.IsEffectivelyVisible).Should().BeEmpty();
                    TextContrast.LowContrast(window).Should().BeEmpty();
                    RenderHost.SaveCapture(window, $"loadout/stage-after-{charges}-charges.png");
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 60_000)]
    public async Task EquippingABankedItemSwapsExistingSlotsAndPreservesEveryCharge()
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage(bank: ArcadeCatalog.Default.Economy.Consumables.Select(item => KeyValuePair.Create(item.Id, 2)), catalog: ArcadeCatalog.Default);
                var slots = new LoadoutViewModel(stage.Economy, Screens.Navigation());
                slots.Initialization.GetAwaiter().GetResult();
                var view = new LoadoutView { DataContext = slots };
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 800, 600);
                try
                {
                    slots.Slots[1].Choose.Execute(null);
                    string first = slots.Slots[0].Name;
                    string second = slots.Slots[1].Name;
                    slots.Items.Single(item => item.Name == first).Choose.Execute(null);
                    slots.FlushForExitAsync().GetAwaiter().GetResult();
                    slots.Slots[1].Name.Should().Be(first);
                    slots.Slots[0].Name.Should().Be(second);
                    stage.Economy.Loadout.Should().OnlyHaveUniqueItems();
                    slots.Items.Should().OnlyContain(item => item.Detail == "×2");
                    TextContrast.LowContrast(window).Should().BeEmpty();
                    RenderHost.SaveCapture(window, "loadout/compact-equipped.png");
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 90_000)]
    public async Task TheSlothAndDragonShareTheBoardAndClockWithoutHidingTheRightRail()
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                string json = ArcadeStage.StageCatalog.Replace("\"number\": 1,", "\"number\": 1, \"visitor\": \"dragon\", \"slothAssist\": true,", StringComparison.Ordinal);
                var stage = new ArcadeStage(catalog: ArcadeCatalog.Parse(json, ModifierCatalog.Default));
                ArcadeGameView view = stage.Game();
                using var game = (ArcadeGameViewModel)view.DataContext!;
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 800, 600);
                try
                {
                    stage.PlayFor(game, TimeSpan.FromSeconds(20));
                    RenderHost.Pump(3);
                    game.Companion.Active.Should().BeTrue();
                    game.Visitor.Active.Should().BeTrue();
                    game.Protection.Should().Contain("Sloth");
                    BossSprite companion = RenderHost.Find<BossSprite>(view, sprite => sprite.Name == "CompanionSprite");
                    companion.LastPlacement.Should().NotBeNull();
                    Button book = RenderHost.Find<Button>(view, button => Equals(button.Content, "Spellbook"));
                    new Rect(window.ClientSize).Contains(new Rect(book.Bounds.Size).TransformToAABB(book.TransformToVisual(window)!.Value)).Should().BeTrue();
                    TextContrast.LowContrast(window).Should().BeEmpty();
                    RenderHost.SaveCapture(window, "visitors/sloth-and-dragon.png");
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(Creatures))]
    public async Task VisitorsPlayAnAuthoredPoseBelowTheLettersWithTheirHudBesideTheBoard(string id)
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                string json = ArcadeStage.StageCatalog.Replace("\"number\": 1,", $"\"number\": 1, \"visitor\": \"{id}\",", StringComparison.Ordinal);
                var stage = new ArcadeStage(catalog: ArcadeCatalog.Parse(json, ModifierCatalog.Default));
                ArcadeGameView view = stage.Game();
                using var game = (ArcadeGameViewModel)view.DataContext!;
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 800, 600);
                try
                {
                    for (int second = 0; second < 30 && game.Session!.Visits!.Phase != VisitPhase.Active; second++)
                    {
                        stage.PlayFor(game, TimeSpan.FromSeconds(1));
                    }

                    RenderHost.Pump(3);
                    game.Visitor.Active.Should().BeTrue();
                    game.Visitor.Name.Should().Be(RoamingCreature.Find(id)!.Name);
                    BossSprite sprite = RenderHost.Find<BossSprite>(view, s => s.Name == "RoamingSprite");
                    sprite.Act.Should().NotBeNull();

                    // The clock ran far faster than real time here, so the artwork may still be decoding on its worker.
                    RenderHost.PumpUntil(() => ArcadeStage.Sprites.TryGet(sprite.Act!.Sheet, out _) && sprite.LastPlacement is not null, "the visitor's artwork");
                    sprite.LastPlacement.Should().NotBeNull();
                    (Point _, double tileSize, Rect art) = sprite.LastPlacement!.Value;
                    art.Center.X.Should().BeApproximately(sprite.Bounds.Width / 2, 0.5, "the visitor is centered on its space");
                    art.Center.Y.Should().BeApproximately(sprite.Bounds.Height / 2, 0.5, "the visitor is centered on its space");
                    Math.Max(art.Width, art.Height).Should().BeApproximately(sprite.Bounds.Width * BossSprite.FillShare, 0.5, "the visitor fills its space");
                    Canvas actor = RenderHost.Find<Canvas>(view, c => c.Name == "VisitorLayer");
                    ItemsControl letters = RenderHost.Find<ItemsControl>(view, c => c.Name == "LetterGrid");
                    var parent = (Panel)letters.Parent!;
                    parent.Children.IndexOf(actor).Should().BeLessThan(parent.Children.IndexOf(letters));
                    actor.IsHitTestVisible.Should().BeFalse();
                    Rect Bounds(Control control) => new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(window)!.Value);
                    Rect rail = Bounds(RenderHost.Find<Control>(view, c => c.Name == "VisitorRail"));
                    new Rect(window.ClientSize).Contains(rail).Should().BeTrue();
                    rail.Right.Should().BeLessThan(Bounds(letters).Left);
                    TextContrast.SmallText(window).Should().BeEmpty();
                    TextContrast.LowContrast(window).Should().BeEmpty();
                    RenderHost.SaveCapture(window, $"visitors/{id}.png");

                    // It arrives, strikes and leaves at the size it acts at.
                    VisitorArt poses = VisitorArt.For(RoamingCreature.Find(id)!);
                    int number = 100;
                    foreach (string sheet in new[] { poses.Approach, poses.Strike, poses.Leave })
                    {
                        sprite.Act = new BossAct(BossActKind.Idle, sheet, SpriteClip.Loop, ++number, 0);
                        RenderHost.Pump(2);
                        sprite.LastPlacement!.Value.TileSize.Should().BeApproximately(tileSize, 0.01, $"{sheet} is drawn at the visitor's size");
                    }
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Theory(Timeout = 120_000)]
    [InlineData(800, 600, true)]
    [InlineData(1280, 800, false)]
    public async Task EveryBoardStyleHasALivePreviewAndFitsTheWardrobe(int width, int height, bool dark)
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                RenderLogSink.Instance.Drain();
                using var styles = new BoardStylesViewModel(HeadlessTestApp.Looks, Screens.Navigation());
                var view = new BoardStylesView { DataContext = styles };
                Window window = RenderHost.Show(view, dark ? ThemeVariant.Dark : ThemeVariant.Light, width, height);
                try
                {
                    foreach (bool trails in _styleSets)
                    {
                        (trails ? styles.TrailsCommand : styles.TilesCommand).Execute(null);
                        foreach (BoardStyleChoice option in styles.Choices)
                        {
                            styles.Selected = option;
                            RenderHost.Pump(2);
                            if (trails)
                            {
                                styles.TrailImage.Should().NotBeNull(option.Style.Name);
                            }
                            else
                            {
                                styles.TileSample.Should().NotBeNull(option.Style.Name);
                            }

                            RenderHost.SaveCapture(window, $"wardrobe/{width}-{option.Style.Id}.png");
                        }

                        TextContrast.SmallText(window).Should().BeEmpty();
                        TextContrast.LowContrast(window).Should().BeEmpty();
                    }
                }
                finally
                {
                    window.Close();
                }

                RenderLogSink.Instance.Drain().Should().BeEmpty();
            },
            TestContext.Current.CancellationToken);
    }

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(GoldTiles))]
    public async Task AGoldTileShowsAtAGlanceWhetherItIsTracedOrHinted(string id)
    {
        await RenderHost.Session.Dispatch(
            async () =>
            {
                ArcadeCosmetic gold = ArcadeCosmetic.All.Single(style => style.Id == id);
                ArcadeCosmetic worldTiles = ArcadeCosmetic.All.Single(style => style.Id == "world-tiles");
                (await HeadlessTestApp.Looks.EquipStyleAsync(gold)).Should().BeTrue();
                HeadlessTestApp.Looks.ShowLook(ArcadeCatalog.Default.GetWorld(gold.WorldId!).LookId);
                GameViewModel game = Screens.CasualGame(hint: false);
                Window window = RenderHost.Show(new GameView { DataContext = game }, ThemeVariant.Light, 1280, 800);
                try
                {
                    Screens.Trace(game, [[0, 0], [0, 1], [0, 2]]);
                    TileViewModel hinted = game.Tiles.Single(tile => tile is { Row: 3, Column: 3 });
                    hinted.IsHintStart = true;
                    RenderHost.SettleUntilStill(window, Screens.SettleTime);
                    RenderHost.SaveCapture(window, $"wardrobe/play-{id}.png");

                    List<NineSliceFrame> faces = RenderHost.FindAll<NineSliceFrame>(window, frame => frame.Classes.Contains("tile"));
                    List<Color> colors = TileFaces.MiddleColors(window, faces);
                    Color FaceOf(Func<TileViewModel, bool> which) => colors[faces.FindIndex(face => face.DataContext is TileViewModel tile && which(tile))];
                    Color plain = FaceOf(tile => tile is { IsSelected: false, IsLit: false });
                    Color traced = FaceOf(tile => tile.IsSelected);
                    Color lit = FaceOf(tile => tile.IsLit);

                    Distance(plain, traced).Should().BeGreaterThan(ClearlyDifferent, "a traced tile ({0}) differs from a plain one ({1})", traced, plain);
                    Distance(plain, lit).Should().BeGreaterThan(ClearlyDifferent, "a hinted tile ({0}) differs from a plain one ({1})", lit, plain);
                    Distance(traced, lit).Should().BeGreaterThan(ClearlyDifferent, "a hinted tile ({0}) differs from a traced one ({1})", lit, traced);
                    TextContrast.LowContrast(window).Should().BeEmpty();
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                    await HeadlessTestApp.Looks.EquipStyleAsync(worldTiles);
                    HeadlessTestApp.Looks.Show(LookContext.Menus);
                }

                return true;
            },
            TestContext.Current.CancellationToken);
    }

    private static double Distance(Color a, Color b) =>
        Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));
}
