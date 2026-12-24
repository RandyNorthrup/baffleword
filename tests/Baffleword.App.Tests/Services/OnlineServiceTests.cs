// <copyright file="OnlineServiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using System.Net;
using AwesomeAssertions;
using Baffleword.App.Services.Online;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Repositories;
using Baffleword.Core.Services;
using Baffleword.Fx;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// Online play over a connection that fails: scores are sent again until they arrive, a closed session signs the device
/// out, and a match's words reach the board whatever the player is doing when the service confirms them.
/// </summary>
public sealed class OnlineServiceTests : IDisposable
{
    private const string Login = """{ "player": { "id": "me", "handle": "Oak" }, "access": "a1", "expires": 99999999999999, "refresh": "r1" }""";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "baffleword-online-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeService _server = new();
    private readonly OnlineVault _vault;
    private readonly OnlineService _online;

    public OnlineServiceTests()
    {
        var endpoint = new Uri("http://127.0.0.1:9/v1/");
        _vault = new OnlineVault(endpoint, _folder);
        _online = new OnlineService(endpoint, _vault, TimeProvider.System, _server);
        _server.Answer("players", HttpStatusCode.OK, Login);
    }

    public void Dispose()
    {
        _online.Dispose();
        _server.Dispose();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(null, false, 5, 3, "You won · 5 to 3")]
    [InlineData(null, false, 3, 5, "Opponent won · 3 to 5")]
    [InlineData(null, false, 4, 4, "Draw · 4 to 4")]
    [InlineData("me", false, 9, 1, "Match conceded · 9 to 1")]
    [InlineData("them", false, 1, 9, "Opponent conceded · 1 to 9")]
    [InlineData(null, true, 7, 0, "Unrated · your opponent never joined · 7 to 0")]
    public void AMatchsOutcome_IsSaidInPlainWords(string? quitter, bool unrated, int mine, int theirs, string expected) =>
        OnlineService.OutcomeOf(Match("finished", mine, theirs) with { Forfeit = quitter, Unrated = unrated }, "me").Should().Be(expected);

    [Fact]
    public async Task AScore_IsSentAgain_UntilTheServiceTakesIt()
    {
        await _online.JoinAsync("Oak");
        _server.Answer("rounds/r7/finish", HttpStatusCode.ServiceUnavailable, "{}");
        _server.Answer("rounds/r7/finish", HttpStatusCode.BadGateway, "{}");
        _server.Answer("rounds/r7/finish", HttpStatusCode.OK, """{ "points": 12, "words": 5, "underReview": false }""");

        Task<string> receipt = _online.FinishAsync(RankedRound());
        bool onItsWay = _online.IsDelivering;
        string result = await receipt;

        onItsWay.Should().BeTrue("closing the game waits a moment for it");
        _online.IsDelivering.Should().BeFalse();
        result.Should().Be("Online score verified · 12 points");
        _server.Count("rounds/r7/finish").Should().Be(3);
    }

    [Fact]
    public async Task AScoreTheServiceRefuses_IsNotSentAgain_AndSaysWhy()
    {
        await _online.JoinAsync("Oak");
        _server.Answer("rounds/r7/finish", HttpStatusCode.Gone, """{ "message": "The time to submit this board has passed." }""");

        (await _online.FinishAsync(RankedRound())).Should().Be("The time to submit this board has passed.");

        _server.Count("rounds/r7/finish").Should().Be(1);
    }

    [Fact]
    public async Task AFinishedMatch_WaitsForTheServiceToCloseTheBoard()
    {
        await _online.JoinAsync("Oak");
        _server.Answer("matches/m1", HttpStatusCode.OK, Json(Match("playing", 4, 6)));
        _server.Answer("matches/m1", HttpStatusCode.OK, Json(Match("finished", 8, 6)));

        OnlineRound round = Open(Match("playing", 4, 6));

        (await _online.FinishAsync(round)).Should().Be("You won · 8 to 6");
    }

    [Fact]
    public async Task ASessionTheServiceClosed_SignsTheDeviceOut()
    {
        await _online.JoinAsync("Oak");
        _server.Answer("friends", HttpStatusCode.Unauthorized, "{}");
        _server.Answer("sessions/refresh", HttpStatusCode.Unauthorized, "{}");

        Func<Task> read = () => _online.GetAsync<System.Text.Json.JsonElement>("friends");

        (await read.Should().ThrowAsync<HttpRequestException>()).WithMessage("Your online session ended. Connect again.");
        _online.Player.Should().BeNull("the lobby offers to connect again, never a dead session");
    }

    [Fact]
    public async Task SigningOut_WorksWithNoConnection()
    {
        await _online.JoinAsync("Oak");
        _server.IsDown = true;

        await _online.SignOutAsync();

        _online.Player.Should().BeNull();
    }

    [Fact]
    public async Task AReplacedKey_IsTheOneBackedUp_AndAFailedReplacementKeepsTheOld()
    {
        await _online.JoinAsync("Oak");
        string first = _online.RecoveryKey();
        _server.Answer("me/device-key", HttpStatusCode.Conflict, """{ "message": "The recovery key could not be replaced. Try again." }""");
        Func<Task> refused = () => _online.ReplaceKeyAsync();
        await refused.Should().ThrowAsync<HttpRequestException>();
        string kept = _online.RecoveryKey();
        _server.Answer("me/device-key", HttpStatusCode.OK, """{ "replaced": true }""");

        await _online.ReplaceKeyAsync();

        kept.Should().Be(first);
        _online.RecoveryKey().Should().HaveLength(43).And.NotBe(first);
        _server.LastBody("me/device-key").Should().Contain(_online.RecoveryKey());

        // Windows always keeps the key. A Linux machine without a running Secret Service can't, and must say so.
        bool isSaved = await _vault.ReadAsync() == _online.RecoveryKey();
        _online.Persistent.Should().Be(isSaved);
        if (OperatingSystem.IsWindows())
        {
            isSaved.Should().BeTrue();
        }
    }

    [Fact]
    public async Task AWordConfirmedWhileTheMatchIsPaused_JoinsTheBoardOnResume_AndTheNextWordStillGoesOut()
    {
        await _online.JoinAsync("Oak");
        GameBoard dealt = new BoardGenerator(NullLogger<BoardGenerator>.Instance).Generate(GameMode.Standard, new BoardSeed(0x2a));
        MatchState open = Match("playing", 0, 0) with { Board = [.. Enumerable.Range(0, 16).Select(index => dealt[index / 4, index % 4].Letter)] };
        using GameViewModel game = OpenGame(_online.OpenMatch(open));
        await game.Initialization;
        TaskCompletionSource held = _server.Hold("matches/m1/word");
        _server.Answer("matches/m1/word", HttpStatusCode.OK, Move(accepted: true, "PANE"));

        Trace(game, [1, 5, 6, 7]);
        game.PauseCommand.Execute(null);
        held.SetResult();
        await WaitForAsync(() => _server.Count("matches/m1/word") == 1 && !_server.IsBusy);
        int whilePaused = game.FoundWords.Count;
        game.ResumeCommand.Execute(null);

        whilePaused.Should().Be(0);
        game.FoundWords.Select(word => word.Word).Should().Equal("PANE");
        game.Score.Should().Be(1);

        _server.Answer("matches/m1/word", HttpStatusCode.OK, Move(accepted: false, "PANE"));
        Trace(game, [5, 6, 7]);
        await WaitForAsync(() => game.LastSubmissionFeedback.Contains("already scored", StringComparison.Ordinal));
        _server.Count("matches/m1/word").Should().Be(2, "the paused reply never broke the chain of moves");
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (int wait = 0; wait < 500 && !condition(); wait++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await Task.Delay(30, TestContext.Current.CancellationToken);
        condition().Should().BeTrue();
    }

    private static string Json(MatchState state) => System.Text.Json.JsonSerializer.Serialize(state, System.Text.Json.JsonSerializerOptions.Web);

    private static string Move(bool accepted, string word) =>
        System.Text.Json.JsonSerializer.Serialize(new MatchMove(accepted, word, Match("playing", 1, 0) with { Mine = ["PANE"], ServerNow = 2_000 }), System.Text.Json.JsonSerializerOptions.Web);

    private static MatchState Match(string state, int mine, int theirs) =>
        new(state, "m1", 4, "race", "Ash", 0, 180_000, 1_000, "000000000000002a", [.. Enumerable.Repeat("A", 16)], mine, theirs, null, null, [], []);

    private static OnlineRound RankedRound() =>
        new(new RankedTicket("r7", "tournament", 4, "000000000000002a", [.. Enumerable.Repeat("A", 16)], 0, 180_000, "tournament", OnlineProtocol.DictionaryHash, "token"), TimeProvider.System);

    private static void Trace(GameViewModel game, int[] path)
    {
        game.BeginDragSelection(game.Tiles[path[0]]);
        foreach (int tile in path.Skip(1))
        {
            game.ExtendDragSelection(game.Tiles[tile]);
        }

        game.EndDragSelection();
    }

    private OnlineRound Open(MatchState match) => _online.Take(_online.OpenMatch(match))!;

    private GameViewModel OpenGame(Core.Setup.GameSetup setup)
    {
        var words = new TrieDictionaryProvider();
        words.LoadWords(["PANE", "ANE"]);
        var solver = new BoardSolver(words, NullLogger<BoardSolver>.Instance);
        var engine = new GameEngine(
            new BoardGenerator(NullLogger<BoardGenerator>.Instance),
            new WordValidator(words, NullLogger<WordValidator>.Instance),
            solver,
            new ScoringService(),
            TimeProvider.System,
            NullLogger<GameEngine>.Instance);
        var audio = new Mock<IAudioManager>();
        audio.Setup(a => a.SoundEffects).Returns(Mock.Of<ISoundEffectPlayer>());
        return new GameViewModel(
            engine,
            Mock.Of<Baffleword.App.Navigation.INavigationService>(),
            Mock.Of<IAchievementService>(),
            Mock.Of<IAchievementRepository>(),
            Mock.Of<IHighScoreService>(),
            Mock.Of<IStatisticsService>(),
            audio.Object,
            new FakeGameSession(setup),
            Mock.Of<Baffleword.App.Services.IToastService>(),
            new FxService(),
            StubDaily.Create(),
            NullLogger<GameViewModel>.Instance,
            online: _online);
    }

    /// <summary>Answers the service's requests in the order given for each path, the last answer standing.</summary>
    private sealed class FakeService : HttpMessageHandler
    {
        private readonly Lock _gate = new();
        private readonly Dictionary<string, Queue<(HttpStatusCode Status, string Body)>> _answers = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Task> _held = new(StringComparer.Ordinal);
        private readonly List<(string Path, string Body)> _requests = [];
        private int _busy;

        public bool IsDown { get; set; }

        public bool IsBusy => Volatile.Read(ref _busy) > 0;

        public void Answer(string path, HttpStatusCode status, string body)
        {
            lock (_gate)
            {
                if (!_answers.TryGetValue(path, out Queue<(HttpStatusCode Status, string Body)>? queue))
                {
                    _answers[path] = queue = new();
                }

                queue.Enqueue((status, body));
            }
        }

        public TaskCompletionSource Hold(string path)
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _held[path] = gate.Task;
            return gate;
        }

        public int Count(string path)
        {
            lock (_gate)
            {
                return _requests.Count(request => request.Path == path);
            }
        }

        public string LastBody(string path)
        {
            lock (_gate)
            {
                return _requests.Last(request => request.Path == path).Body;
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _busy);
            try
            {
                string path = request.RequestUri!.AbsolutePath["/v1/".Length..];
                string body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
                if (_held.TryGetValue(path, out Task? gate))
                {
                    await gate.WaitAsync(cancellationToken);
                }

                (HttpStatusCode Status, string Body) answer;
                lock (_gate)
                {
                    _requests.Add((path, body));
                    if (IsDown || !_answers.TryGetValue(path, out Queue<(HttpStatusCode Status, string Body)>? queue) || queue.Count == 0)
                    {
                        throw new HttpRequestException("No connection.");
                    }

                    answer = queue.Dequeue();
                }

                return new HttpResponseMessage(answer.Status) { Content = new StringContent(answer.Body, System.Text.Encoding.UTF8, "application/json") };
            }
            finally
            {
                Interlocked.Decrement(ref _busy);
            }
        }
    }
}
