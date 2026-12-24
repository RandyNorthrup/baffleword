// <copyright file="DisplaySettings.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Core.Repositories;
using Microsoft.Extensions.Logging;

/// <summary>
/// Persists the display settings under <see cref="ModeKey"/>, <see cref="WindowKey"/> and <see cref="UiSizeKey"/>, as
/// the theme is persisted, and tells the main window when they change.
/// </summary>
public sealed class DisplaySettings : IDisplaySettings
{
    /// <summary>
    /// The settings key that stores the display mode ("Fullscreen", "Windowed" or "Maximized").
    /// </summary>
    public const string ModeKey = "Display.Mode";

    /// <summary>
    /// The settings key that stores the last mode other than fullscreen ("Windowed" or "Maximized"), which F11 and
    /// Alt+Enter return to, kept on its own so it survives a restart in fullscreen.
    /// </summary>
    public const string WindowedModeKey = "Display.WindowedMode";

    /// <summary>
    /// The settings key that stores the windowed bounds ("x,y,width,height": the corner in screen pixels, the size in
    /// device-independent pixels).
    /// </summary>
    public const string WindowKey = "Display.Window";

    /// <summary>
    /// The settings key that stores the UI size ("Auto", "Percent100", "Percent125" or "Percent150").
    /// </summary>
    public const string UiSizeKey = "Display.UiSize";

    private readonly ISettingsRepository _settingsRepository;
    private readonly ILogger<DisplaySettings> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="DisplaySettings"/> class.
    /// </summary>
    /// <param name="settingsRepository">The settings repository.</param>
    /// <param name="logger">The logger instance.</param>
    public DisplaySettings(ISettingsRepository settingsRepository, ILogger<DisplaySettings> logger)
    {
        _settingsRepository = settingsRepository ?? throw new ArgumentNullException(nameof(settingsRepository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public DisplayMode Mode { get; private set; } = DisplayMode.Fullscreen;

    /// <inheritdoc/>
    public DisplayMode WindowedMode { get; private set; } = DisplayMode.Windowed;

    /// <inheritdoc/>
    public WindowBounds? WindowedBounds { get; private set; }

    /// <inheritdoc/>
    public UiSize UiSize { get; private set; } = UiSize.Auto;

    /// <inheritdoc/>
    public async Task LoadAsync()
    {
        DisplayMode mode = DisplayMode.Fullscreen;
        DisplayMode windowedMode = DisplayMode.Windowed;
        WindowBounds? bounds = null;
        UiSize size = UiSize.Auto;
        try
        {
            string? storedMode = await _settingsRepository.GetAsync(ModeKey).ConfigureAwait(true);
            if (storedMode is not null && !TryParseName(storedMode, out mode))
            {
                _logger.LogWarning("Ignoring unknown display mode {Value}; using Fullscreen", storedMode);
                mode = DisplayMode.Fullscreen;
            }

            string? storedWindowed = await _settingsRepository.GetAsync(WindowedModeKey).ConfigureAwait(true);
            if (storedWindowed is not null && TryParseName(storedWindowed, out DisplayMode parsedWindowed) && parsedWindowed != DisplayMode.Fullscreen)
            {
                windowedMode = parsedWindowed;
            }
            else if (mode == DisplayMode.Maximised)
            {
                windowedMode = DisplayMode.Maximised;
            }

            string? storedWindow = await _settingsRepository.GetAsync(WindowKey).ConfigureAwait(true);
            if (storedWindow is not null)
            {
                if (WindowBounds.TryParse(storedWindow, out WindowBounds parsed))
                {
                    bounds = parsed;
                }
                else
                {
                    _logger.LogWarning("Ignoring unreadable window bounds {Value}", storedWindow);
                }
            }

            string? storedSize = await _settingsRepository.GetAsync(UiSizeKey).ConfigureAwait(true);
            if (storedSize is not null && !TryParseName(storedSize, out size))
            {
                _logger.LogWarning("Ignoring unknown UI size {Value}; using Auto", storedSize);
                size = UiSize.Auto;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error loading the display settings; using the defaults");
            mode = DisplayMode.Fullscreen;
            windowedMode = DisplayMode.Windowed;
            bounds = null;
            size = UiSize.Auto;
        }

        Mode = mode;
        WindowedMode = windowedMode;
        WindowedBounds = bounds;
        UiSize = size;
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Display: {Mode}, UI size {Size}", mode, size);
        }
    }

    /// <inheritdoc/>
    public async Task SetModeAsync(DisplayMode mode)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown display mode.");
        }

        if (Mode != mode)
        {
            Mode = mode;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        if (mode != DisplayMode.Fullscreen)
        {
            WindowedMode = mode;
        }

        // The mode before fullscreen is stored with every mode, fullscreen included, so F11 after a restart always
        // returns to it, whatever the settings held before.
        await _settingsRepository.SetAsync(WindowedModeKey, WindowedMode.ToString()).ConfigureAwait(true);
        await _settingsRepository.SetAsync(ModeKey, mode.ToString()).ConfigureAwait(true);
    }

    /// <inheritdoc/>
    public Task ToggleFullscreenAsync() => SetModeAsync(Mode == DisplayMode.Fullscreen ? WindowedMode : DisplayMode.Fullscreen);

    /// <inheritdoc/>
    public async Task SetUiSizeAsync(UiSize size)
    {
        if (!Enum.IsDefined(size))
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown UI size.");
        }

        if (UiSize != size)
        {
            UiSize = size;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        await _settingsRepository.SetAsync(UiSizeKey, size.ToString()).ConfigureAwait(true);
    }

    /// <inheritdoc/>
    public async Task SaveWindowedBoundsAsync(WindowBounds bounds)
    {
        if (WindowedBounds == bounds)
        {
            return;
        }

        WindowedBounds = bounds;
        await _settingsRepository.SetAsync(WindowKey, bounds.Format()).ConfigureAwait(true);
    }

    // A stored name, case-insensitive; numbers are refused, so a stored "7" never casts to an undefined value.
    private static bool TryParseName<T>(string value, out T parsed)
        where T : struct, Enum
    {
        string trimmed = value.Trim();
        if (trimmed.Length > 0 && !char.IsAsciiDigit(trimmed[0]) && trimmed[0] != '-'
            && Enum.TryParse(trimmed, ignoreCase: true, out parsed) && Enum.IsDefined(parsed))
        {
            return true;
        }

        parsed = default;
        return false;
    }
}
