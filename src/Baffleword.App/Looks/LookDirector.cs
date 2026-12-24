// <copyright file="LookDirector.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Core.Setup;

/// <summary>
/// Chooses the look for each screen as the player navigates: a round and its results show the scape chosen for the
/// round's play style; Settings keeps whatever shows (the menu look from the menu, the round's scape from the pause
/// menu); every other screen shows the menu look. It runs inside the navigation change, before the new screen's first
/// frame, so a screen never appears in the previous look.
/// </summary>
public sealed class LookDirector : IDisposable
{
    private readonly INavigationService _navigation;
    private readonly IGameSession _session;
    private readonly ILookService _looks;
    private bool _started;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LookDirector"/> class.
    /// </summary>
    /// <param name="navigation">The navigation service whose screen changes choose the look.</param>
    /// <param name="session">The session that knows the round's setup.</param>
    /// <param name="looks">The look service.</param>
    public LookDirector(INavigationService navigation, IGameSession session, ILookService looks)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _looks = looks ?? throw new ArgumentNullException(nameof(looks));
    }

    /// <summary>
    /// Starts following navigation and shows the look of the current screen.
    /// </summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started)
        {
            return;
        }

        _started = true;
        _navigation.NavigationChanged += OnNavigationChanged;
        OnScreenChanged(_navigation.CurrentViewModel);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _navigation.NavigationChanged -= OnNavigationChanged;
    }

    private void OnNavigationChanged(object? sender, EventArgs e) => OnScreenChanged(_navigation.CurrentViewModel);

    private void OnScreenChanged(ViewModelBase? screen)
    {
        switch (screen)
        {
            case ArcadeGameViewModel arcade:
                // A Level Run shows its world's look (the menu look until the world looks ship); Endless the menu look.
                _looks.Show(arcade.Look);
                break;
            case GameViewModel or RoundResultsViewModel:
                // Arcade rounds have their own screen; no classic round is an Arcade round.
                PlayStyle style = _session.CurrentSetup.Style;
                _looks.Show(style == PlayStyle.Arcade ? LookContext.Menus : LookContext.Round(style));
                break;
            case SettingsViewModel or null:
                break;
            default:
                _looks.Show(LookContext.Menus);
                break;
        }
    }
}
