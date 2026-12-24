// <copyright file="MainMenuViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using System.Globalization;
using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Moq;
using Xunit;

public sealed class MainMenuViewModelTests
{
    private readonly Mock<INavigationService> _navigation = new();
    private readonly Mock<IAppExit> _appExit = new();
    private readonly MainMenuViewModel _sut;

    public MainMenuViewModelTests()
    {
        _sut = new MainMenuViewModel(_navigation.Object, new AllWorldsReached(), _appExit.Object);
    }

    [Fact]
    public void PlayCommand_OpensThePlayHub()
    {
        _sut.PlayCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<PlayViewModel>(), Times.Once);
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Never, "the board is chosen on the Play hub, not on the menu");
    }

    [Fact]
    public void HighScoresCommand_NavigatesToHighScoresViewModel()
    {
        _sut.HighScoresCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<HighScoresViewModel>(), Times.Once);
    }

    [Fact]
    public void AchievementsCommand_NavigatesToAchievementsViewModel()
    {
        _sut.AchievementsCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<AchievementsViewModel>(), Times.Once);
    }

    [Fact]
    public void StatisticsCommand_NavigatesToStatisticsViewModel()
    {
        _sut.StatisticsCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<StatisticsViewModel>(), Times.Once);
        _navigation.Verify(n => n.NavigateTo<HighScoresViewModel>(), Times.Never);
        _navigation.Verify(n => n.NavigateTo<AchievementsViewModel>(), Times.Never);
    }

    [Fact]
    public void VersionText_MatchesAssemblyVersionWithoutBuildMetadata()
    {
        // AssemblyName.Version comes from AssemblyVersionAttribute, independent of the
        // AssemblyInformationalVersionAttribute that VersionText is derived from.
        Version assemblyVersion = typeof(App).Assembly.GetName().Version!;
        string expected = string.Create(
            CultureInfo.InvariantCulture,
            $"v{assemblyVersion.Major}.{assemblyVersion.Minor}.{assemblyVersion.Build}");

        _sut.VersionText.Should().Be(expected);
        _sut.VersionText.Should().NotContain("+");
    }

    /// <summary>
    /// The title shows the version the game was built as, so a report names the release it is about.
    /// </summary>
    [Fact]
    public void VersionText_IsTheGamesOwnVersion()
    {
        Version version = typeof(MainMenuViewModel).Assembly.GetName().Version!;
        _sut.VersionText.Should().Be($"v{version.ToString(3)}");
    }

    [Theory]
    [InlineData("1.5.7+08eb99c4d2f1", "v1.5.7")]
    [InlineData("2.0.0-beta.1+sha.abc", "v2.0.0-beta.1")]
    [InlineData("1.5.7", "v1.5.7")]
    public void FormatVersionText_StripsBuildMetadata(string informationalVersion, string expected)
    {
        MainMenuViewModel.FormatVersionText(informationalVersion, new Version(9, 9, 9, 9)).Should().Be(expected);
    }

    [Fact]
    public void FormatVersionText_WithoutInformationalVersion_FallsBackToAssemblyVersion()
    {
        MainMenuViewModel.FormatVersionText(null, new Version(1, 2, 3, 4)).Should().Be("v1.2.3");
        MainMenuViewModel.FormatVersionText(null, null).Should().BeEmpty();
    }

    [Fact]
    public void HowToPlayCommand_NavigatesToHowToPlayViewModel()
    {
        _sut.HowToPlayCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<HowToPlayViewModel>(), Times.Once);
    }

    [Fact]
    public void SettingsCommand_NavigatesToSettingsViewModel()
    {
        _sut.SettingsCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<SettingsViewModel>(), Times.Once);
    }

    [Fact]
    public void AboutCommand_NavigatesToAboutViewModel()
    {
        _sut.AboutCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<AboutViewModel>(), Times.Once);
        _navigation.Verify(n => n.NavigateTo<SettingsViewModel>(), Times.Never);
    }

    [Fact]
    public void AllCommands_AreNotNull()
    {
        _sut.PlayCommand.Should().NotBeNull();
        _sut.HighScoresCommand.Should().NotBeNull();
        _sut.AchievementsCommand.Should().NotBeNull();
        _sut.StatisticsCommand.Should().NotBeNull();
        _sut.HowToPlayCommand.Should().NotBeNull();
        _sut.SettingsCommand.Should().NotBeNull();
        _sut.AboutCommand.Should().NotBeNull();
    }

    [Fact]
    public void Constructor_WithNullNavigation_ThrowsArgumentNullException()
    {
        Action act = () => new MainMenuViewModel(null!, new AllWorldsReached(), _appExit.Object);

        act.Should().Throw<ArgumentNullException>().WithParameterName("navigation");
    }

    [Fact]
    public void Constructor_WithNullWorldProgress_ThrowsArgumentNullException()
    {
        Action act = () => new MainMenuViewModel(_navigation.Object, null!, _appExit.Object);

        act.Should().Throw<ArgumentNullException>().WithParameterName("worldProgress");
    }

    [Fact]
    public void WorldProgress_IsTheOneTheTitleFollows()
    {
        var progress = new Mock<IWorldProgress>();

        new MainMenuViewModel(_navigation.Object, progress.Object, _appExit.Object).WorldProgress.Should().BeSameAs(progress.Object);
    }

    [Fact]
    public void Quit_LeavesTheGame_ThroughTheAppExit_AndNavigatesNowhere()
    {
        _appExit.Setup(e => e.ExitAsync()).Returns(Task.CompletedTask);

        _sut.QuitCommand.Execute(null);

        _appExit.Verify(e => e.ExitAsync(), Times.Once);
        _navigation.VerifyNoOtherCalls();
    }

    [Fact]
    public void Constructor_ThrowsOnNullAppExit()
    {
        Action act = () => new MainMenuViewModel(_navigation.Object, new AllWorldsReached(), null!);
        act.Should().Throw<ArgumentNullException>().WithParameterName("appExit");
    }
}
