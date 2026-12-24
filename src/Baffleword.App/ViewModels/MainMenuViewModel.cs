// <copyright file="MainMenuViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Reflection;
using System.Windows.Input;
using Baffleword.App.Navigation;
using Baffleword.App.Services;

/// <summary>
/// ViewModel for the main menu view (the title screen). "Play" opens the Play hub, where the player picks a setup. The
/// title's table shows each world's easter-egg prop once the player has reached that world (<see cref="WorldProgress"/>).
/// </summary>
public sealed class MainMenuViewModel : ViewModelBase
{
    private readonly INavigationService _navigation;
    private readonly IAppExit _appExit;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainMenuViewModel"/> class.
    /// </summary>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="worldProgress">The Arcade worlds the player has reached.</param>
    /// <param name="appExit">Leaves the game, for Quit.</param>
    public MainMenuViewModel(INavigationService navigation, IWorldProgress worldProgress, IAppExit appExit)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _appExit = appExit ?? throw new ArgumentNullException(nameof(appExit));
        WorldProgress = worldProgress ?? throw new ArgumentNullException(nameof(worldProgress));

        PlayCommand = new RelayCommand(OnPlay);
        HighScoresCommand = new RelayCommand(OnHighScores);
        AchievementsCommand = new RelayCommand(OnAchievements);
        StatisticsCommand = new RelayCommand(OnStatistics);
        HowToPlayCommand = new RelayCommand(OnHowToPlay);
        SettingsCommand = new RelayCommand(OnSettings);
        AboutCommand = new RelayCommand(OnAbout);
        QuitCommand = new RelayCommand(() => _ = _appExit.ExitAsync());
        VersionText = BuildVersionText(typeof(App).Assembly);
    }

    /// <summary>
    /// Gets the application version for display (for example "v1.5.7"), without build metadata.
    /// </summary>
    public string VersionText { get; }

    /// <summary>
    /// Gets the Arcade worlds the player has reached, which decide the title's props.
    /// </summary>
    public IWorldProgress WorldProgress { get; }

    /// <summary>
    /// Gets the command to open the Play hub.
    /// </summary>
    public ICommand PlayCommand { get; }

    /// <summary>
    /// Gets the command to view high scores.
    /// </summary>
    public ICommand HighScoresCommand { get; }

    /// <summary>
    /// Gets the command to view achievements.
    /// </summary>
    public ICommand AchievementsCommand { get; }

    /// <summary>
    /// Gets the command to view lifetime statistics.
    /// </summary>
    public ICommand StatisticsCommand { get; }

    /// <summary>
    /// Gets the command to view How to Play.
    /// </summary>
    public ICommand HowToPlayCommand { get; }

    /// <summary>
    /// Gets the command to open settings.
    /// </summary>
    public ICommand SettingsCommand { get; }

    /// <summary>
    /// Gets the command to open the About screen (version and credits).
    /// </summary>
    public ICommand AboutCommand { get; }

    /// <summary>
    /// Gets the command that leaves the game: the window's state is saved first, so the next start opens where the
    /// player left.
    /// </summary>
    public ICommand QuitCommand { get; }

    /// <summary>
    /// Formats a display version from an informational version, falling back to the assembly version.
    /// </summary>
    /// <param name="informationalVersion">The informational version, possibly carrying "+metadata".</param>
    /// <param name="assemblyVersion">The assembly version used when no informational version exists.</param>
    /// <returns>The display version such as "v1.5.7", or an empty string when neither is available.</returns>
    internal static string FormatVersionText(string? informationalVersion, Version? assemblyVersion)
    {
        if (!string.IsNullOrWhiteSpace(informationalVersion))
        {
            // Strip SemVer build metadata such as the "+<commit sha>" suffix added by the SDK.
            int metadataStart = informationalVersion.IndexOf('+', StringComparison.Ordinal);
            string version = metadataStart >= 0 ? informationalVersion[..metadataStart] : informationalVersion;
            return "v" + version;
        }

        return assemblyVersion is null ? string.Empty : "v" + assemblyVersion.ToString(3);
    }

    /// <summary>
    /// Builds the display version of an assembly from its informational and assembly versions.
    /// </summary>
    /// <param name="assembly">The assembly.</param>
    /// <returns>The display version such as "v1.5.7".</returns>
    internal static string BuildVersionText(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return FormatVersionText(
            assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            assembly.GetName().Version);
    }

    private void OnPlay()
    {
        _navigation.NavigateTo<PlayViewModel>();
    }

    private void OnHighScores()
    {
        _navigation.NavigateTo<HighScoresViewModel>();
    }

    private void OnAchievements()
    {
        _navigation.NavigateTo<AchievementsViewModel>();
    }

    private void OnStatistics()
    {
        _navigation.NavigateTo<StatisticsViewModel>();
    }

    private void OnHowToPlay()
    {
        _navigation.NavigateTo<HowToPlayViewModel>();
    }

    private void OnSettings()
    {
        _navigation.NavigateTo<SettingsViewModel>();
    }

    private void OnAbout()
    {
        _navigation.NavigateTo<AboutViewModel>();
    }
}
