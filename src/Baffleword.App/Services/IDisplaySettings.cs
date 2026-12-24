// <copyright file="IDisplaySettings.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

/// <summary>
/// Loads, applies and persists the player's display settings: the display mode, the windowed bounds and the UI size.
/// The main window follows <see cref="Changed"/>.
/// </summary>
public interface IDisplaySettings
{
    /// <summary>
    /// Occurs when the display mode or the UI size changes.
    /// </summary>
    event EventHandler? Changed;

    /// <summary>
    /// Gets the display mode currently applied (<see cref="DisplayMode.Fullscreen"/> on first run).
    /// </summary>
    DisplayMode Mode { get; }

    /// <summary>
    /// Gets the last mode other than fullscreen, which F11 and Alt+Enter return to (<see cref="DisplayMode.Windowed"/>
    /// until the player picks another).
    /// </summary>
    DisplayMode WindowedMode { get; }

    /// <summary>
    /// Gets where the window last sat in <see cref="DisplayMode.Windowed"/>, or <see langword="null"/> when it never has.
    /// </summary>
    WindowBounds? WindowedBounds { get; }

    /// <summary>
    /// Gets the UI size currently applied (<see cref="UiSize.Auto"/> on first run).
    /// </summary>
    UiSize UiSize { get; }

    /// <summary>
    /// Reads the stored settings. Missing or unreadable values apply the defaults (fullscreen, no stored bounds, Auto);
    /// this method never throws for storage failures.
    /// </summary>
    /// <returns>A task that completes once the settings are read.</returns>
    Task LoadAsync();

    /// <summary>
    /// Applies a display mode immediately (raising <see cref="Changed"/>), then persists it.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <returns>A task that completes once the mode has been saved.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined <see cref="DisplayMode"/>.</exception>
    Task SetModeAsync(DisplayMode mode);

    /// <summary>
    /// Switches between fullscreen and <see cref="WindowedMode"/>, as F11 and Alt+Enter do.
    /// </summary>
    /// <returns>A task that completes once the new mode has been saved.</returns>
    Task ToggleFullscreenAsync();

    /// <summary>
    /// Applies a UI size immediately (raising <see cref="Changed"/>), then persists it.
    /// </summary>
    /// <param name="size">The UI size.</param>
    /// <returns>A task that completes once the size has been saved.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined <see cref="UiSize"/>.</exception>
    Task SetUiSizeAsync(UiSize size);

    /// <summary>
    /// Records and persists where the window sits in <see cref="DisplayMode.Windowed"/>.
    /// </summary>
    /// <param name="bounds">The bounds.</param>
    /// <returns>A task that completes once the bounds have been saved.</returns>
    Task SaveWindowedBoundsAsync(WindowBounds bounds);
}
