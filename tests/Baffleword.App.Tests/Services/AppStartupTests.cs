// <copyright file="AppStartupTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Core.Services;
using Baffleword.Data;
using Moq;
using Xunit;

public sealed class AppStartupTests
{
    private readonly List<string> _calls = [];
    private readonly Mock<IBafflewordDatabase> _database = new();
    private readonly Mock<IThemeService> _theme = new();
    private readonly Mock<IEffectsSettings> _effects = new();
    private readonly Mock<IDisplaySettings> _display = new();
    private readonly Mock<ILookService> _looks = new();
    private readonly Mock<IAchievementService> _achievements = new();
    private readonly Mock<INavigationService> _navigation = new();
    private readonly AppStartup _sut;

    public AppStartupTests()
    {
        _database.Setup(d => d.InitializeAsync()).Callback(() => _calls.Add("database")).Returns(Task.CompletedTask);
        _theme.Setup(t => t.LoadAsync()).Callback(() => _calls.Add("theme")).Returns(Task.CompletedTask);
        _effects.Setup(e => e.LoadAsync()).Callback(() => _calls.Add("effects")).Returns(Task.CompletedTask);
        _display.Setup(d => d.LoadAsync()).Callback(() => _calls.Add("display")).Returns(Task.CompletedTask);
        _looks.Setup(l => l.LoadAsync()).Callback(() => _calls.Add("looks")).Returns(Task.CompletedTask);
        _achievements.Setup(a => a.LoadAsync()).Callback(() => _calls.Add("achievements")).Returns(Task.CompletedTask);
        _navigation.Setup(n => n.NavigateTo<MainMenuViewModel>()).Callback(() => _calls.Add("menu"));
        _sut = new AppStartup(_database.Object, _theme.Object, _effects.Object, _display.Object, _looks.Object, _achievements.Object, _navigation.Object);
    }

    [Fact]
    public async Task RunAsync_ShowsTheWindow_OnlyOnceTheStoredThemeEffectsAndDisplayApply_ThenLoadsBehindTheSplash()
    {
        await _sut.RunAsync(ShowWindow, LoadContent);

        // The window shows once, after the database and the player's theme, effects and display settings, and before
        // the slower loads, which run behind the splash until the title replaces it.
        _calls.Should().Equal("database", "theme", "effects", "display", "window", "looks", "achievements", "content", "menu");
        _theme.Verify(t => t.LoadAsync(), Times.Once);
        _effects.Verify(e => e.LoadAsync(), Times.Once);
        _display.Verify(d => d.LoadAsync(), Times.Once);
        _looks.Verify(l => l.LoadAsync(), Times.Once);
        _achievements.Verify(a => a.LoadAsync(), Times.Once);
    }

    [Fact]
    public async Task RunAsync_WhenTheDatabaseFails_StopsBeforePreferencesTheWindowContentAndMenu()
    {
        _database.Setup(d => d.InitializeAsync()).ThrowsAsync(new InvalidOperationException("db unavailable"));

        Func<Task> act = () => _sut.RunAsync(ShowWindow, LoadContent);

        // The caller shows the window with the error screen.
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("db unavailable");
        _calls.Should().BeEmpty();
        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Never);
    }

    [Fact]
    public async Task RunAsync_WhenContentLoadingFails_HasShownTheWindow_ButNotTheMainMenu()
    {
        Func<Task> act = () => _sut.RunAsync(ShowWindow, () => throw new InvalidOperationException("content failed"));

        await act.Should().ThrowAsync<InvalidOperationException>();
        _calls.Should().Equal("database", "theme", "effects", "display", "window", "looks", "achievements");
    }

    [Fact]
    public async Task RunAsync_NullArguments_Throw()
    {
        Func<Task> noContent = () => _sut.RunAsync(ShowWindow, null!);
        Func<Task> noWindow = () => _sut.RunAsync(null!, LoadContent);

        await noContent.Should().ThrowAsync<ArgumentNullException>();
        await noWindow.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_ThrowsOnNullDisplaySettings()
    {
        Action act = () => _ = new AppStartup(_database.Object, _theme.Object, _effects.Object, null!, _looks.Object, _achievements.Object, _navigation.Object);

        act.Should().Throw<ArgumentNullException>().WithParameterName("displaySettings");
    }

    // The window's first frame arrives a moment after it shows; nothing may load before it does.
    private async Task ShowWindow()
    {
        await Task.Yield();
        _calls.Add("window");
    }

    private Task LoadContent()
    {
        _calls.Add("content");
        return Task.CompletedTask;
    }
}
