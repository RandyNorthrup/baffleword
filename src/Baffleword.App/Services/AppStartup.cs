// <copyright file="AppStartup.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Core.Services;
using Baffleword.Data;

/// <summary>
/// Runs the ordered application start-up sequence: database, the player's stored theme, effects and display
/// preferences, then the window shows (already in the player's theme, mode and size, with the splash), then the menu
/// look, the achievements, the content loads, and the main menu.
/// </summary>
/// <remarks>
/// Kept separate from <see cref="App"/> so the order and the preference loads are covered by tests:
/// a start-up that skipped the stored theme or reduced-motion choice would otherwise go unnoticed.
/// </remarks>
public sealed class AppStartup
{
    private readonly IBafflewordDatabase _database;
    private readonly IThemeService _themeService;
    private readonly IEffectsSettings _effectsSettings;
    private readonly IDisplaySettings _displaySettings;
    private readonly Looks.ILookService _looks;
    private readonly IAchievementService _achievements;
    private readonly INavigationService _navigation;

    /// <summary>
    /// Initializes a new instance of the <see cref="AppStartup"/> class.
    /// </summary>
    /// <param name="database">The database to initialize and migrate.</param>
    /// <param name="themeService">The theme service that applies the stored theme.</param>
    /// <param name="effectsSettings">The effects settings that apply reduced motion and quality.</param>
    /// <param name="displaySettings">The display settings the window opens with (mode, bounds and UI size).</param>
    /// <param name="looks">The look service that reads the looks and the stored scape choices.</param>
    /// <param name="achievements">The achievement service whose unlocks and progress are restored.</param>
    /// <param name="navigation">The navigation service that shows the main menu.</param>
    public AppStartup(
        IBafflewordDatabase database,
        IThemeService themeService,
        IEffectsSettings effectsSettings,
        IDisplaySettings displaySettings,
        Looks.ILookService looks,
        IAchievementService achievements,
        INavigationService navigation)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _themeService = themeService ?? throw new ArgumentNullException(nameof(themeService));
        _effectsSettings = effectsSettings ?? throw new ArgumentNullException(nameof(effectsSettings));
        _displaySettings = displaySettings ?? throw new ArgumentNullException(nameof(displaySettings));
        _looks = looks ?? throw new ArgumentNullException(nameof(looks));
        _achievements = achievements ?? throw new ArgumentNullException(nameof(achievements));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
    }

    /// <summary>
    /// Runs start-up. Any failure propagates before the main menu is shown.
    /// </summary>
    /// <param name="showWindowAsync">Shows the main window, once the stored theme and display settings are applied, and
    /// completes when it has drawn: the loads that follow keep the UI thread busy, and a window that hasn't drawn yet is a
    /// see-through frame.</param>
    /// <param name="loadContentAsync">Loads audio, the dictionary and music.</param>
    /// <returns>A task that completes when the main menu is shown.</returns>
    public async Task RunAsync(Func<Task> showWindowAsync, Func<Task> loadContentAsync)
    {
        ArgumentNullException.ThrowIfNull(showWindowAsync);
        ArgumentNullException.ThrowIfNull(loadContentAsync);

        await _database.InitializeAsync().ConfigureAwait(true);

        // The stored theme, effects and display settings are read before the window shows, so it opens once, in the
        // player's theme, mode and size, and never flashes the default theme or a small window first. They are quick,
        // and everything slower loads behind the splash.
        await _themeService.LoadAsync().ConfigureAwait(true);
        await _effectsSettings.LoadAsync().ConfigureAwait(true);
        await _displaySettings.LoadAsync().ConfigureAwait(true);
        await showWindowAsync().ConfigureAwait(true);

        // The menu look (and the scape choices, which need the settings) before any screen shows.
        await _looks.LoadAsync().ConfigureAwait(true);

        // Restore unlocks (migrating legacy rows to keys) and progress counters before any round can run.
        await _achievements.LoadAsync().ConfigureAwait(true);

        await loadContentAsync().ConfigureAwait(true);

        _navigation.NavigateTo<MainMenuViewModel>();
    }
}
