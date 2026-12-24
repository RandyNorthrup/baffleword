// <copyright file="OnlinePlayFlowTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Services.Online;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>Exercises two disposable accounts against the real Worker and desktop screens.</summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class OnlinePlayFlowTests
{
    [Fact(Explicit = true, Timeout = 300_000)]
    public async Task TwoDevicesPlayRankedWordsBothMatchFormatsTheCupAndArcadeCourses()
    {
        await RenderHost.Session.Dispatch(Run, TestContext.Current.CancellationToken);
    }

    private static void Run()
    {
        // The local service, unless BAFFLEWORD_ONLINE_URL names another one, such as the hosted service after a deploy.
        Uri endpoint = Environment.GetEnvironmentVariable("BAFFLEWORD_ONLINE_URL") is { Length: > 0 }
            ? OnlineService.Endpoint()
            : new UriBuilder(Uri.UriSchemeHttp, "127.0.0.1", 8787, "v1/").Uri;
        string root = Path.Combine(Path.GetTempPath(), "baffleword-online-play-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string file = Path.Combine(root, "game.db");
        var registrations = new ServiceCollection();
        App.ConfigureServices(registrations, new Application(), file);
        using OnlineService first = Client(endpoint, Path.Combine(root, "first"));
        using OnlineService second = Client(endpoint, Path.Combine(root, "second"));
        registrations.AddSingleton(_ => first);
        string connection = new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString();
        registrations.AddSingleton(_ => new BafflewordDatabase(connection, NullLogger<BafflewordDatabase>.Instance));
        using ServiceProvider services = registrations.BuildServiceProvider();
        string suffix = Guid.NewGuid().ToString("N")[..10];
        string oak = "Oak" + suffix;
        string ash = "Ash" + suffix;
        try
        {
            Await(services.GetRequiredService<AppStartup>().RunAsync(() => Task.CompletedTask, () =>
            {
                App.InitializeDictionary(services);
                return Task.CompletedTask;
            }));
            INavigationService nav = services.GetRequiredService<INavigationService>();
            ((MainMenuViewModel)nav.CurrentViewModel!).PlayCommand.Execute(null);
            ((PlayViewModel)nav.CurrentViewModel!).OnlineCommand.Execute(null);
            var lobby = (OnlineLobbyViewModel)nav.CurrentViewModel!;
            Capture(new OnlineLobbyView { DataContext = lobby }, "online/guest.png");
            lobby.Handle = oak;
            lobby.Consent = true;
            lobby.Join.Execute(null);
            RenderHost.PumpUntil(() => !lobby.Busy, "device sign-in");
            lobby.SignedIn.Should().BeTrue(lobby.Status);
            Await(second.JoinAsync(ash));
            lobby.Person = ash;
            lobby.FriendAction.Execute("request");
            RenderHost.PumpUntil(() => !lobby.Busy, "friend request");
            Await(second.PostAsync<FriendList>("friends/accept", new { handle = oak }));
            lobby.Tab = 1;
            lobby.Refresh.Execute(null);
            RenderHost.PumpUntil(() => !lobby.Busy, "the accepted friend to appear");
            lobby.CanChat.Should().BeTrue();
            lobby.Phrase = "Well played!";
            lobby.CompetitionAction.Execute("phrase");
            RenderHost.PumpUntil(() => !lobby.Busy, "the friends-only quick message to arrive");
            lobby.Conversation.Should().Contain(line => line.Contains("Well played!", StringComparison.Ordinal));
            Capture(new OnlineLobbyView { DataContext = lobby }, "online/friends.png");
            lobby.Tab = 2;
            Capture(new OnlineLobbyView { DataContext = lobby }, "online/account.png");
            Await(lobby.SaveExportAsync(async data =>
            {
                using var exported = await System.Text.Json.JsonDocument.ParseAsync(data).ConfigureAwait(false);
                exported.RootElement.GetProperty("account")[0].GetProperty("handle").GetString().Should().Be(oak);
            }));
            lobby.Tab = 4;
            lobby.CompetitionAction.Execute("cup");
            RenderHost.PumpUntil(() => !lobby.Busy, "the current cup to load");
            lobby.CanEnterCup.Should().BeTrue(lobby.Status);
            Capture(new OnlineLobbyView { DataContext = lobby }, "online/cup.png");
            lobby.Tab = 0;
            lobby.Style = 2;
            lobby.Code = new BoardCode(GameMode.Standard, new BoardSeed(42)).ToString();
            lobby.Play.Execute(null);
            RenderHost.PumpUntil(() => nav.CurrentViewModel is GameViewModel, "the signed board to start");
            var game = (GameViewModel)nav.CurrentViewModel!;
            Await(game.Initialization);
            Trace(game, [1, 5, 6, 7]);
            game.FoundWords.Should().Contain(w => w.Word == "PANE");
            game.PauseCommand.Execute(null);
            game.SubmitOnlineCommand.Execute(null);
            RenderHost.PumpUntil(() => nav.CurrentViewModel is RoundResultsViewModel { OnlineResult: var message } && message.Contains("verified", StringComparison.Ordinal), "the signed result to appear");
            var result = (RoundResultsViewModel)nav.CurrentViewModel!;
            result.OnlineResult.Should().Be("Online score verified · 1 point");
            result.SubtitleText.Should().Be("Board-code challenge · Standard");
            result.HasBoardCode.Should().BeTrue();
            result.Trophy.Should().BeNull();
            result.NewRoundText.Should().Be("Online Play");
            result.NewRoundCommand.Execute(null);
            var returned = nav.CurrentViewModel.Should().BeOfType<OnlineLobbyViewModel>().Which;
            RenderHost.PumpUntil(() => !returned.Busy, "the board-code standings to load");
            returned.Code.Should().Be(lobby.Code);
            returned.Entries.Should().Contain(entry => entry.Handle == oak && entry.Points == 1);
            var table = Await(second.StandingsAsync("size=4&style=seeded&key=000000000000002a&scope=friends"));
            table.Entries.Should().Contain(entry => entry.Handle == oak && entry.Points == 1);
            using (var local = new SqliteConnection(connection))
            {
                local.Open();
                using var query = local.CreateCommand();
                query.CommandText = "SELECT COUNT(*) FROM HighScores";
                query.ExecuteScalar().Should().Be(0L);
            }

            VerifyScheduledBoards(services, nav);
            VerifyMatch(services, nav, first, second, claim: true);
            VerifyMatch(services, nav, first, second, claim: false);
            VerifyEndless(services, nav, first);
            VerifyWeekly(services, nav, first);
        }
        finally
        {
            if (first.Player?.Handle == oak)
            {
                Await(first.DeleteAsync(oak));
            }

            if (second.Player?.Handle == ash)
            {
                Await(second.DeleteAsync(ash));
            }

            Await(services.GetRequiredService<IAchievementService>().FlushAsync());
        }
    }

    private static void VerifyScheduledBoards(ServiceProvider services, INavigationService nav)
    {
        var lobby = (OnlineLobbyViewModel)nav.CurrentViewModel!;
        lobby.Style = 1;
        lobby.Play.Execute(null);
        SubmitOneWord(services, nav, "Ranked Daily");
        lobby = (OnlineLobbyViewModel)nav.CurrentViewModel!;
        lobby.Style.Should().Be(1);
        lobby.Play.Execute(null);
        RenderHost.PumpUntil(() => !lobby.Busy, "the Daily attempt check");
        lobby.Status.Should().Contain("already");
        lobby.Tab = 4;
        lobby.CompetitionAction.Execute("cup");
        RenderHost.PumpUntil(() => !lobby.Busy, "the cup to open");
        for (int stage = 1; stage <= 3; stage++)
        {
            lobby.CupStage.Should().Be(stage);
            lobby.CompetitionAction.Execute("enter");
            SubmitOneWord(services, nav, "Word Cup");
            lobby = (OnlineLobbyViewModel)nav.CurrentViewModel!;
            lobby.Tab.Should().Be(4);
            lobby.CupResults.Should().HaveCount(stage);
            lobby.Entries.Should().Contain(entry => entry.Points >= stage);
        }

        lobby.CanEnterCup.Should().BeFalse();
    }

    private static void SubmitOneWord(ServiceProvider services, INavigationService nav, string competition)
    {
        RenderHost.PumpUntil(() => nav.CurrentViewModel is GameViewModel, "the next competitive board");
        var game = (GameViewModel)nav.CurrentViewModel!;
        Await(game.Initialization);
        string word = FindWord(services, game, out int[] path);
        Trace(game, path);
        game.FoundWords.Should().Contain(entry => entry.Word == word);
        game.PauseCommand.Execute(null);
        game.SubmitOnlineCommand.Execute(null);
        RenderHost.PumpUntil(() => nav.CurrentViewModel is RoundResultsViewModel r && r.OnlineResult.Contains("verified", StringComparison.Ordinal), "the verified score");
        var result = (RoundResultsViewModel)nav.CurrentViewModel!;
        result.StyleName.Should().Be(competition);
        result.HasBoardCode.Should().BeFalse();
        result.NewRoundCommand.Execute(null);
        RenderHost.PumpUntil(() => nav.CurrentViewModel is OnlineLobbyViewModel { Busy: false }, "the competition to reopen");
    }

    private static string FindWord(ServiceProvider services, GameViewModel game, out int[] path)
    {
        int width = game.BoardColumns;
        var board = new GameBoard(game.Tiles.Chunk(width)
            .Select(row => row.Select(tile => new BoardCell(tile.Letter, tile.Row, tile.Column, tile.IsBlocked)).ToArray()).ToArray());
        int minimum = width == 4 ? 3 : 4;
        string word = services.GetRequiredService<IBoardSolver>().Solve(board, minimum).OrderBy(w => w.Length).ThenBy(w => w, StringComparer.Ordinal).First();
        WordPathFinder.TryFind(board, word, out var positions).Should().BeTrue();
        path = [.. positions.Select(cell => (cell.Row * width) + cell.Column)];
        return word;
    }

    private static void VerifyMatch(ServiceProvider services, INavigationService nav, OnlineService first, OnlineService second, bool claim)
    {
        nav.NavigateTo<OnlineLobbyViewModel>();
        var lobby = (OnlineLobbyViewModel)nav.CurrentViewModel!;
        lobby.Tab = 3;
        string format = claim ? "claim" : "race";
        lobby.Format = claim ? 1 : 0;
        lobby.CompetitionAction.Execute("queue");
        RenderHost.PumpUntil(() => !lobby.Busy, "the first player to join matchmaking");
        MatchState paired = Await(second.PostAsync<MatchState>("matchmaking", new { size = 4, format }));
        paired.State.Should().BeOneOf("waiting", "countdown");

        // The second player keeps asking, as the lobby does: a search nobody asks about is a player who left.
        DateTime asked = DateTime.UtcNow;
        RenderHost.PumpUntil(
            () =>
            {
                if (DateTime.UtcNow - asked > TimeSpan.FromSeconds(2))
                {
                    Await(second.GetAsync<MatchState>("matchmaking"));
                    asked = DateTime.UtcNow;
                }

                return nav.CurrentViewModel is GameViewModel { IsLiveMatch: true };
            },
            "the rating window to widen and the shared board to open",
            TimeSpan.FromSeconds(45));
        paired = Await(second.GetAsync<MatchState>("matchmaking"));
        paired.Id.Should().NotBeNull();
        var game = (GameViewModel)nav.CurrentViewModel!;
        Await(game.Initialization);
        string word = FindWord(services, game, out int[] path);
        Trace(game, path);
        RenderHost.PumpUntil(() => game.FoundWords.Any(w => w.Word == word), "the claim to score in the desktop game");
        MatchMove repeated = Await(second.PostAsync<MatchMove>($"matches/{paired.Id}/word", new { path }));
        repeated.Accepted.Should().Be(!claim);
        Capture(new GameView { DataContext = game }, $"online/{format}-board.png");
        game.PauseCommand.Execute(null);
        game.QuickChatCommand.Execute("Nice word!");
        RenderHost.PumpUntil(() => game.MatchMessage.Contains("Nice word!", StringComparison.Ordinal), "match quick chat");
        Capture(new GameView { DataContext = game }, $"online/{format}-pause.png");
        game.ResumeCommand.Execute(null);
        Await(second.PostAsync<MatchState>($"matches/{paired.Id}/concede", new { }));
        RenderHost.PumpUntil(() => nav.CurrentViewModel is RoundResultsViewModel { OnlineResult: var result } && result.Contains("conceded", StringComparison.OrdinalIgnoreCase), "the opponent's concession to reach the result");
        first.Player.Should().NotBeNull();
    }

    private static void VerifyEndless(ServiceProvider services, INavigationService nav, OnlineService first)
    {
        nav.NavigateTo<OnlineLobbyViewModel>();
        var lobby = (OnlineLobbyViewModel)nav.CurrentViewModel!;
        lobby.Style = 3;
        lobby.Play.Execute(null);
        RenderHost.PumpUntil(() => nav.CurrentViewModel is ArcadeGameViewModel, "a server-issued Endless run to open");
        var game = (ArcadeGameViewModel)nav.CurrentViewModel!;
        Await(game.Initialization);
        game.HasLoadout.Should().BeFalse();
        bool traced = false;
        DateTime limit = DateTime.UtcNow.AddSeconds(115);
        while (game.IsPlaying && DateTime.UtcNow < limit)
        {
            while (game.Intro is { } card)
            {
                card.CloseCommand.Execute(null);
            }

            if (!traced)
            {
                TraceArcade(game, services.GetRequiredService<IBoardSolver>());
                game.Session!.Score.Should().BeGreaterThan(0);
                traced = true;
            }

            Await(game.OnClockTickAsync());
            RenderHost.Pump(1);
            Thread.Sleep(100);
        }

        game.IsEndlessOver.Should().BeTrue();
        RenderHost.PumpUntil(() => !game.OnlineResult.StartsWith("Checking", StringComparison.Ordinal), "the judge to replay the Endless run", TimeSpan.FromSeconds(30));
        game.OnlineResult.Should().Contain("verified", game.OnlineResult);
        Await(first.ArcadeTableAsync("kind=endless&scope=around")).Entries.Should().Contain(e => e.Handle == first.Player!.Handle && e.Points == game.Session!.Score);
        game.ReplayLabel.Should().Be("Online Play");
        game.RetryCommand.Execute(null);
        RenderHost.PumpUntil(() => nav.CurrentViewModel is OnlineLobbyViewModel { Busy: false, Style: 3 }, "the Endless standings");
    }

    private static void VerifyWeekly(ServiceProvider services, INavigationService nav, OnlineService first)
    {
        var lobby = (OnlineLobbyViewModel)nav.CurrentViewModel!;
        lobby.Style = 4;
        lobby.Play.Execute(null);
        RenderHost.PumpUntil(() => nav.CurrentViewModel is ArcadeGameViewModel, "the weekly course");
        var game = (ArcadeGameViewModel)nav.CurrentViewModel!;
        Await(game.Initialization);
        game.HasLoadout.Should().BeFalse();
        IBoardSolver solver = services.GetRequiredService<IBoardSolver>();
        for (int stage = 1; stage <= 3; stage++)
        {
            RenderHost.PumpUntil(() => game.IsPlaying, "the next weekly stage");
            DateTime limit = DateTime.UtcNow.AddSeconds(90);
            while (game.IsPlaying && DateTime.UtcNow < limit)
            {
                while (game.Intro is { } card)
                {
                    card.CloseCommand.Execute(null);
                }

                if (game.CanFinishStage)
                {
                    game.FinishStageCommand.Execute(null);
                    break;
                }

                Await(Task.Delay(1200));
                Await(game.OnClockTickAsync());
                if (game.IsPlaying)
                {
                    TraceArcade(game, solver);
                }
            }

            RenderHost.PumpUntil(() => game.IsResultsOpen, "the weekly stage result");
            if (stage < 3)
            {
                game.IsLevelComplete.Should().BeTrue(game.ResultDetailText);
                game.ContinueCommand.Execute(null);
            }
        }

        game.IsWorldCleared.Should().BeTrue(game.ResultDetailText);
        RenderHost.PumpUntil(() => game.OnlineResult.Contains("verified", StringComparison.Ordinal), "the independently replayed weekly score");
        game.OnlineResult.Should().Contain("verified", game.OnlineResult);
        var scores = Await(first.ArcadeTableAsync("kind=weekly&scope=around"));
        scores.Entries.Should().Contain(entry => entry.Handle == first.Player!.Handle && entry.Points > 0);
        game.RetryCommand.Execute(null);
        RenderHost.PumpUntil(() => nav.CurrentViewModel is OnlineLobbyViewModel { Busy: false, Style: 4 }, "the weekly standings");
    }

    private static void TraceArcade(ArcadeGameViewModel game, IBoardSolver solver)
    {
        var session = game.Session!;
        var board = session.Board.ToGameBoard();
        string? word = solver.Solve(board, session.Rules.MinimumWordLength)
            .Except(session.Words.Select(w => w.Word), StringComparer.Ordinal)
            .OrderByDescending(w => w.Length).ThenBy(w => w, StringComparer.Ordinal).FirstOrDefault();
        if (word is null || !WordPathFinder.TryFind(board, word, out var cells))
        {
            return;
        }

        var path = cells.Select(cell => game.Tiles.Single(t => t.Row == cell.Row && t.Column == cell.Column && !t.IsBursting)).ToArray();
        game.BeginDragSelection(path[0]);
        foreach (ArcadeTileViewModel tile in path.Skip(1))
        {
            game.ExtendDragSelection(tile);
        }

        game.EndDragSelection();
    }

    private static OnlineService Client(Uri uri, string directory)
    {
        return new OnlineService(uri, new OnlineVault(uri, directory), TimeProvider.System);
    }

    private static void Trace(GameViewModel game, int[] path)
    {
        game.BeginDragSelection(game.Tiles[path[0]]);
        foreach (int index in path.Skip(1))
        {
            game.ExtendDragSelection(game.Tiles[index]);
        }

        game.EndDragSelection();
    }

    private static void Capture(Control page, string name)
    {
        Window window = RenderHost.Show(page, ThemeVariant.Dark, 800, 600);
        try
        {
            RenderHost.Pump(3);
            RenderHost.SaveCapture(window, name);
            TextContrast.SmallText(window).Should().BeEmpty();
            TextContrast.LowContrast(window).Should().BeEmpty();
        }
        finally
        {
            window.Close();
        }
    }

    private static T Await<T>(Task<T> task)
    {
        Await((Task)task);
        return task.GetAwaiter().GetResult();
    }

    private static void Await(Task task)
    {
        RenderHost.PumpUntil(() => task.IsCompleted, "the local game service to respond", TimeSpan.FromSeconds(30));
        task.GetAwaiter().GetResult();
    }
}
