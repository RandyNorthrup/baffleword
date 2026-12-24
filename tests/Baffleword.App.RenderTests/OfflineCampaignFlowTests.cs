// <copyright file="OfflineCampaignFlowTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Effects;
using Baffleword.App.Looks;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Arcade;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Baffleword.Data;
using Baffleword.Fx.Engine;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

[Collection(HeadlessRenderGroup.Name)]
public sealed class OfflineCampaignFlowTests
{
    [Fact(Timeout = 120_000)]
    public async Task OfflineProfileCanWinTheWeeklyAndFinishTheFinalCampaignWorld()
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                string file = Path.Combine(Path.GetTempPath(), $"baffleword-composition-{Guid.NewGuid():N}.db");
                var registrations = new ServiceCollection();
                var clock = new SteppedClock();
                App.ConfigureServices(registrations, new Application(), file);
                registrations.AddSingleton<TimeProvider>(clock);
                string connectionString = new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString();
                registrations.AddSingleton(_ => new BafflewordDatabase(connectionString, NullLogger<BafflewordDatabase>.Instance));
                ServiceProvider services = registrations.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
                try
                {
                    AppStartup startup = services.GetRequiredService<AppStartup>();
                    Task boot = startup.RunAsync(() => Task.CompletedTask, () =>
                    {
                        App.InitializeDictionary(services);
                        return Task.CompletedTask;
                    });
                    RenderHost.PumpUntil(() => boot.IsCompleted, "the offline game to initialize");
                    boot.GetAwaiter().GetResult();
                    INavigationService navigation = services.GetRequiredService<INavigationService>();
                    ((MainMenuViewModel)navigation.CurrentViewModel!).PlayCommand.Execute(null);
                    var play = (PlayViewModel)navigation.CurrentViewModel!;
                    play.ArcadeCommand.Execute(null);
                    var hub = (ArcadeHubViewModel)navigation.CurrentViewModel!;
                    hub.Initialization.GetAwaiter().GetResult();
                    hub.Worlds.Should().HaveCount(12);
                    hub.WeeklyCommand.Execute(null);
                    if (hub.ShowPrimer)
                    {
                        hub.ContinueFromPrimerCommand.Execute(null);
                    }

                    var game = (ArcadeGameViewModel)navigation.CurrentViewModel!;
                    bool showedShop = false;
                    game.PropertyChanged += (_, change) =>
                    {
                        if (change.PropertyName == nameof(game.Phase))
                        {
                            showedShop |= game.IsShopOpen;
                        }
                    };
                    RenderHost.PumpUntil(() => game.Initialization.IsCompleted, "the weekly course to open");
                    game.Initialization.GetAwaiter().GetResult();
                    game.Mode.Should().Be(ArcadeMode.WeeklyGauntlet);
                    game.HasLoadout.Should().BeFalse();
                    IBoardSolver solver = services.GetRequiredService<IBoardSolver>();
                    for (int stage = 0; stage < 3; stage++)
                    {
                        PlayLevel(game, clock, solver);
                        if (stage < 2)
                        {
                            game.IsLevelComplete.Should().BeTrue(game.ResultDetailText);
                            game.ContinueCommand.Execute(null);
                            game.IsShopOpen.Should().BeFalse();
                        }
                    }

                    game.IsWorldCleared.Should().BeTrue();
                    showedShop.Should().BeFalse("Weekly stages advance without opening the shop");
                    game.CanShareChallenge.Should().BeTrue();
                    game.BackToArcadeCommand.Execute(null);
                    var finished = (ArcadeHubViewModel)navigation.CurrentViewModel!;
                    finished.Initialization.GetAwaiter().GetResult();
                    finished.WeeklyScores.Should().Contain("#1");
                    finished.TotalStars.Should().Be(0, "a weekly course does not award campaign stars");
                    finished.JournalCommand.Execute(null);
                    var journal = (TileopediaViewModel)navigation.CurrentViewModel!;
                    journal.Group = 2;
                    journal.Pages.Should().HaveCount(12);
                    journal.Filter = "octopus";
                    journal.Selected!.Name.Should().Be("Giant Octopus");
                    journal.HandleEscape();
                    navigation.CurrentViewModel.Should().BeSameAs(finished);
                    VerifyCampaignEnding(services, navigation, finished, clock, solver);
                }
                finally
                {
                    services.GetRequiredService<IAchievementService>().FlushAsync().GetAwaiter().GetResult();
                    services.Dispose();
                    RenderHost.PumpUntil(() => DeleteClosedProfile(file), "the isolated profile to close");
                }
            },
            TestContext.Current.CancellationToken);
    }

    private static void VerifyCampaignEnding(ServiceProvider services, INavigationService navigation, ArcadeHubViewModel hub, SteppedClock clock, IBoardSolver solver)
    {
        IArcadeProgressService progress = services.GetRequiredService<IArcadeProgressService>();
        IArcadeProgressRepository stored = services.GetRequiredService<IArcadeProgressRepository>();
        IReadOnlyList<ArcadeWorld> worlds = progress.Catalog.Worlds;
        foreach (ArcadeWorld cleared in worlds.Take(worlds.Count - 1))
        {
            foreach (ArcadeLevelDefinition level in cleared.Levels)
            {
                var record = new ArcadeLevelResult
                {
                    WorldId = cleared.Id,
                    Level = level.Number,
                    Score = level.Target + 250,
                    Stars = 2,
                    BossDefeated = level.Boss is not null,
                };
                stored.RecordLevelAsync(record, clock.GetUtcNow().UtcDateTime).GetAwaiter().GetResult();
            }
        }

        hub.BackCommand.Execute(null);
        ((PlayViewModel)navigation.CurrentViewModel!).ArcadeCommand.Execute(null);
        var returningHub = (ArcadeHubViewModel)navigation.CurrentViewModel!;
        returningHub.Initialization.GetAwaiter().GetResult();
        returningHub.Worlds[^1].CanPlay.Should().BeTrue();
        returningHub.Worlds[^1].PlayCommand.Execute(null);
        var game = (ArcadeGameViewModel)navigation.CurrentViewModel!;
        RenderHost.PumpUntil(() => game.Initialization.IsCompleted, "the final world to open");
        game.Initialization.GetAwaiter().GetResult();
        for (int level = 1; level <= worlds[^1].Levels.Count; level++)
        {
            PlayLevel(game, clock, solver, level == worlds[^1].Levels.Count ? services.GetRequiredService<SpriteLibrary>() : null);
            if (level < worlds[^1].Levels.Count)
            {
                game.IsLevelComplete.Should().BeTrue($"stage {level}, phase {game.Phase}, {game.ResultTitle}, {game.ResultDetailText}, {game.ResultScoreText}");
                if (level == 1)
                {
                    BuyAndEquipFirstTool(game, navigation);
                }
                else
                {
                    game.ContinueCommand.Execute(null);
                }

                game.IsShopOpen.Should().BeTrue();
                game.NextLevelCommand.Execute(null);
            }
        }

        game.IsTrophyStage.Should().BeTrue();
        game.TrophyHeading.Should().Be("Twelve Worlds Cleared!");
        game.ResultDetailText.Should().Contain("132 levels cleared");
        game.BackToArcadeCommand.Execute(null);
        var complete = (ArcadeHubViewModel)navigation.CurrentViewModel!;
        complete.Initialization.GetAwaiter().GetResult();
        complete.CampaignProgress.Should().Be("Campaign Complete!");
    }

    private static void BuyAndEquipFirstTool(ArcadeGameViewModel game, INavigationService navigation)
    {
        var view = new ArcadeGameView { DataContext = game };
        Window window = RenderHost.Show(view, ThemeVariant.Dark, 1280, 800);
        try
        {
            Click(view.FindControl<Button>("ContinueButton")!);
            RenderHost.PumpUntil(() => game.IsShopOpen, "the end-of-level shop");
            ArcadeShopOfferViewModel offer = game.ShopOffers.First(item => item.CanBuy && item.Offer.Consumable.Kind != ConsumableKind.ExtraLife);
            string before = offer.HeldText;
            Click(view.GetVisualDescendants().OfType<Button>().Single(button => ReferenceEquals(button.Command, offer.BuyCommand)));
            RenderHost.PumpUntil(() => offer.HeldText != before, "a shop purchase to reach the bank");
            Click(view.FindControl<Button>("ShopLoadoutButton")!);
            RenderHost.PumpUntil(() => navigation.CurrentViewModel is LoadoutViewModel, "the shop Loadout button to open the bank");
            var loadout = (LoadoutViewModel)navigation.CurrentViewModel!;
            RenderHost.PumpUntil(() => loadout.Initialization.IsCompleted, "the shop loadout to open");
            loadout.Initialization.GetAwaiter().GetResult();
            loadout.Items.Should().NotBeEmpty();
            loadout.Slots[1].Choose.Execute(null);
            loadout.Items.Single(item => item.Name == offer.Name).Choose.Execute(null);
            Task assignment = loadout.FlushForExitAsync();
            RenderHost.PumpUntil(() => assignment.IsCompleted, "the equipped item to save");
            assignment.GetAwaiter().GetResult();
            loadout.Slots[1].Name.Should().Be(offer.Name);
            loadout.BackCommand.Execute(null);
            navigation.CurrentViewModel.Should().BeSameAs(game);
        }
        finally
        {
            window.Close();
        }

        void Click(Button button)
        {
            RenderHost.Pump(2);
            button.IsEffectivelyEnabled.Should().BeTrue();
            Point point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            RenderHost.Pump(2);
        }
    }

    private static void PlayLevel(ArcadeGameViewModel game, SteppedClock clock, IBoardSolver solver, SpriteLibrary? captureSprites = null)
    {
        RenderHost.PumpUntil(() => game.IsPlaying, "the next stage to accept input");
        while (game.Intro is { } card)
        {
            card.CloseCommand.Execute(null);
        }

        ArcadeSession session = game.Session!;
        for (int turn = 0; turn < 200 && game.IsPlaying; turn++)
        {
            while (game.Intro is { } introduced)
            {
                introduced.CloseCommand.Execute(null);
                RenderHost.Pump(1);
            }

            if (game.CanFinishStage)
            {
                game.FinishStageCommand.Execute(null);
                break;
            }

            clock.Advance(TimeSpan.FromSeconds(3));
            Task tick = game.OnClockTickAsync();
            if (!tick.IsCompleted)
            {
                RenderHost.PumpUntil(() => tick.IsCompleted, "the stage clock and its profile writes");
            }

            tick.GetAwaiter().GetResult();
            RenderHost.Pump(1);
            if (game.IsPlaying)
            {
                GameBoard board = session.Board.ToGameBoard();
                string? word = solver.Solve(board, session.Rules.MinimumWordLength)
                    .Except(session.Words.Select(w => w.Word), StringComparer.Ordinal)
                    .OrderByDescending(w => w.Length).FirstOrDefault();
                if (word is not null && WordPathFinder.TryFind(board, word, out var path))
                {
                    ArcadeTileViewModel[] tiles = [.. path.Select(cell => game.Tiles.Single(t => !t.IsBursting && t.Row == cell.Row && t.Column == cell.Column))];
                    game.BeginDragSelection(tiles[0]);
                    foreach (ArcadeTileViewModel tile in tiles.Skip(1))
                    {
                        game.ExtendDragSelection(tile);
                    }

                    game.EndDragSelection();
                    if (captureSprites is not null && game.Score > 0 && game.IsPlaying)
                    {
                        clock.Advance(TimeSpan.FromSeconds(1));
                        Task settle = game.OnClockTickAsync();
                        RenderHost.PumpUntil(() => settle.IsCompleted, "the scored tiles to finish falling");
                        settle.GetAwaiter().GetResult();
                        CaptureBoss(game, captureSprites);
                        captureSprites = null;
                    }
                }
            }
        }

        session.IsOver.Should().BeTrue($"{game.LevelText}, phase {game.Phase}, elapsed {session.Timer.Elapsed}, remaining {session.Timer.Remaining}, intro {game.Intro?.Card.Name}");
        RenderHost.PumpUntil(() => game.IsResultsOpen, "the finished stage to publish the saved result");
    }

    private static void CaptureBoss(ArcadeGameViewModel game, SpriteLibrary sprites)
    {
        HeadlessTestApp.Looks.Show(game.Look);
        var view = new ArcadeGameView { DataContext = game };
        ArcadeScope.SetSprites(view, sprites);
        var window = RenderHost.Show(view, ThemeVariant.Dark, 1280, 800);
        try
        {
            var sprite = RenderHost.Find<BossSprite>(view);
            RenderHost.PumpUntil(() => sprite.LastPlacement is not null && game.BossStatus is not null, "the final boss and its health meter");
            RenderHost.SettleUntilStill(window, Screens.SettleTime);
            if (game.IsFever)
            {
                TextContrast.Measure(window).Should().ContainSingle(reading => reading.Text == game.FeverText && reading.Passes);
            }

            RenderHost.SaveCapture(window, "campaign/final-boss.png");
        }
        finally
        {
            window.Close();
            HeadlessTestApp.Looks.Show(LookContext.Menus);
        }
    }

    private static bool DeleteClosedProfile(string file)
    {
        try
        {
            File.Delete(file);
            return true;
        }
        catch (IOException error) when ((error.HResult & 0xffff) == 32)
        {
            // On Windows, the last asynchronous save may still have the file open during shutdown.
            return false;
        }
    }
}
