// <copyright file="SettingsOverAGame.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Navigation;

using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

/// <summary>
/// The real navigation as the container wires it, for a game screen a test builds: Settings opens over its pause, and
/// the tutorial is replayed from Settings.
/// </summary>
internal sealed class SettingsOverAGame : IDisposable
{
    private readonly ServiceProvider _services;
    private ViewModelBase? _game;

    public SettingsOverAGame()
    {
        var onboarding = new Mock<IOnboarding>();
        var audio = new Mock<IAudioManager> { DefaultValue = DefaultValue.Mock };
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddTransient(_ => (GameViewModel)_game!);
        services.AddTransient(_ => (ArcadeGameViewModel)_game!);
        services.AddTransient(provider => new SettingsViewModel(
            new Mock<ISettingsRepository>().Object,
            provider.GetRequiredService<INavigationService>(),
            audio.Object,
            new Mock<IThemeService>().Object,
            new Mock<IEffectsSettings>().Object,
            new Mock<IDisplaySettings>().Object,
            NullLogger<SettingsViewModel>.Instance,
            onboarding: onboarding.Object));
        services.AddTransient(provider => new TutorialViewModel(
            provider.GetRequiredService<INavigationService>(),
            new FakeGameSession(),
            onboarding.Object,
            NullLogger<TutorialViewModel>.Instance));
        _services = services.BuildServiceProvider();
    }

    /// <summary>Gets the navigation the game screen is given.</summary>
    public INavigationService Navigation => _services.GetRequiredService<INavigationService>();

    /// <summary>Shows the game screen, as navigating to it does.</summary>
    /// <typeparam name="TGame">The game screen's type.</typeparam>
    /// <param name="game">The game screen.</param>
    public void Show<TGame>(TGame game)
        where TGame : ViewModelBase
    {
        _game = game;
        Navigation.NavigateTo<TGame>();
    }

    /// <summary>Replays the tutorial from the Settings screen now showing.</summary>
    public void ReplayTutorial()
    {
        var settings = (SettingsViewModel)Navigation.CurrentViewModel!;
        settings.ReplayTutorialCommand.Execute(null);
    }

    public void Dispose() => _services.Dispose();
}
