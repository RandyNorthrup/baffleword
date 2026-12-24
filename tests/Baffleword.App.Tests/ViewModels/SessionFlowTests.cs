// <copyright file="SessionFlowTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Models;
using Baffleword.Core.Repositories;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Fx;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The whole hand-off, through the real navigation service and game session: menu, Play hub, game, results and
/// "New Round" all play the setup the player chose.
/// </summary>
public sealed class SessionFlowTests : IDisposable
{
    private readonly ManualTimeProvider _clock = new();
    private readonly InMemorySettingsRepository _settings = new();
    private readonly List<GameSetup> _startedWith = [];
    private readonly ServiceProvider _provider;

    public SessionFlowTests()
    {
        GameRound? current = null;
        var engine = new Mock<IGameEngine>();
        engine.Setup(e => e.StartRound(It.IsAny<GameSetup>())).Returns((GameSetup setup) =>
        {
            _startedWith.Add(setup);
            current = new GameRound(CreateTestBoard(), setup, _clock);
            return current;
        });
        engine.Setup(e => e.EndRound()).Returns(() =>
        {
            current!.State = GameRoundState.Ended;
            return current;
        });
        var achievements = new Mock<IAchievementService>();
        achievements.Setup(a => a.CheckAchievements(It.IsAny<GameRound>(), It.IsAny<GameStatistics>())).Returns([]);
        var statistics = new Mock<IStatisticsService>();
        statistics.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics());

        var services = new ServiceCollection();
        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<ISettingsRepository>(_settings);
        services.AddSingleton<IGameSession, GameSession>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton(engine.Object);
        services.AddSingleton(achievements.Object);
        services.AddSingleton(new Mock<IAchievementRepository>().Object);
        services.AddSingleton(new Mock<IHighScoreService>().Object);
        services.AddSingleton(statistics.Object);
        services.AddSingleton(new Mock<IAudioManager> { DefaultValue = DefaultValue.Mock }.Object);
        services.AddSingleton(new Mock<IToastService>().Object);
        services.AddSingleton(new Mock<IAppExit>().Object);
        services.AddSingleton<IFxService>(NullFxService.Instance);
        services.AddSingleton(StubDaily.Create());
        services.AddSingleton<IClipboardService>(new FakeClipboard());
        services.AddSingleton<IWorldProgress, AllWorldsReached>();
        services.AddSingleton(Baffleword.App.Tests.Looks.NoLooks.Service());
        services.AddTransient<MainMenuViewModel>();
        services.AddTransient<PlayViewModel>();
        services.AddTransient<GameViewModel>();
        services.AddTransient<RoundResultsViewModel>();
        _provider = services.BuildServiceProvider();
    }

    // The container owns the navigation service and disposes it, and the screen it holds, with itself.
    private INavigationService Navigation => _provider.GetRequiredService<INavigationService>();

    [Fact]
    public async Task MenuThenPlayHub_StartsTheChosenSetup_AndNewRoundReplaysIt()
    {
        Navigation.NavigateTo<MainMenuViewModel>();

        Current<MainMenuViewModel>().PlayCommand.Execute(null);
        Current<PlayViewModel>().Sections[0].Cards.Single(card => card.Title == "Super Board").PlayCommand.Execute(null);

        GameViewModel firstRound = Current<GameViewModel>();
        _startedWith.Should().Equal([GameSetup.Tournament(GameMode.SuperBoard)], "the game plays the card the player chose");
        firstRound.ModeName.Should().Be("Super Board");
        firstRound.TimerDuration.Should().Be(TimeSpan.FromMinutes(4));

        _clock.Advance(TimeSpan.FromMinutes(4));
        await firstRound.OnClockTickAsync();
        RoundResultsViewModel results = Current<RoundResultsViewModel>();
        results.ModeName.Should().Be("Super Board");

        results.NewRoundCommand.Execute(null);

        Current<GameViewModel>().Should().NotBeSameAs(firstRound);
        _startedWith.Should().Equal(
            [GameSetup.Tournament(GameMode.SuperBoard), GameSetup.Tournament(GameMode.SuperBoard)],
            "New Round replays the same setup");
        (await new GameSession(_settings, NullLogger<GameSession>.Instance).LoadLastSetupAsync())
            .Should().Be(GameSetup.Tournament(GameMode.SuperBoard), "the choice is remembered for next time");
    }

    [Fact]
    public void QuittingAndPickingAnotherBoard_PlaysTheNewBoard()
    {
        Navigation.NavigateTo<MainMenuViewModel>();
        Current<MainMenuViewModel>().PlayCommand.Execute(null);
        Current<PlayViewModel>().Sections[0].Cards[0].PlayCommand.Execute(null);

        Current<GameViewModel>().QuitCommand.Execute(null);
        Current<MainMenuViewModel>().PlayCommand.Execute(null);
        Current<PlayViewModel>().Sections[0].Cards[1].PlayCommand.Execute(null);

        _startedWith.Should().Equal(GameSetup.Tournament(GameMode.Standard), GameSetup.Tournament(GameMode.BigBoard));
        Current<GameViewModel>().ModeName.Should().Be("Big Board");
    }

    [Fact]
    public void BackFromThePlayHub_ReturnsToTheMenuWithoutStartingARound()
    {
        Navigation.NavigateTo<MainMenuViewModel>();
        Current<MainMenuViewModel>().PlayCommand.Execute(null);

        Current<PlayViewModel>().BackCommand.Execute(null);

        Current<MainMenuViewModel>().Should().NotBeNull();
        _startedWith.Should().BeEmpty();
        _settings.Values.Should().NotContainKey(GameSession.LastSetupSettingKey);
    }

    public void Dispose() => _provider.Dispose();

    private static GameBoard CreateTestBoard()
    {
        BoardCell[][] cells = Enumerable.Range(0, 4)
            .Select(row => Enumerable.Range(0, 4).Select(col => new BoardCell(((char)('A' + (row * 4) + col)).ToString(), row, col)).ToArray())
            .ToArray();
        return new GameBoard(cells);
    }

    private T Current<T>()
        where T : ViewModelBase =>
        Navigation.CurrentViewModel.Should().BeOfType<T>().Subject;
}
