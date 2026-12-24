// <copyright file="SettingsViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using System.Windows.Input;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.Audio;
using Baffleword.Core.Arcade;
using Baffleword.Core.Repositories;
using Baffleword.Fx;
using Microsoft.Extensions.Logging;

/// <summary>
/// ViewModel for the settings view.
/// </summary>
public sealed class SettingsViewModel : ViewModelBase, IDisposable, IEscapeHandler
{
    private readonly ISettingsRepository _settingsRepository;
    private readonly INavigationService _navigation;
    private readonly IAudioManager _audioManager;
    private readonly IThemeService _themeService;
    private readonly IEffectsSettings _effectsSettings;
    private readonly IDisplaySettings _displaySettings;
    private readonly ILogger<SettingsViewModel> _logger;
    private readonly IIntroCardStore? _introCards;
    private readonly IOnboarding? _onboarding;

    private double _sfxVolume;
    private double _musicVolume;
    private bool _sfxVolumeChanged;
    private bool _musicVolumeChanged;
    private bool _disposed;
    private string _introCardsText = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsViewModel"/> class.
    /// </summary>
    /// <param name="settingsRepository">The settings repository.</param>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="audioManager">The audio manager.</param>
    /// <param name="themeService">The theme service.</param>
    /// <param name="effectsSettings">The visual-effects preferences (reduced motion and effects quality).</param>
    /// <param name="displaySettings">The display preferences (display mode and UI size).</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="introCards">Where the Arcade's intro cards seen are remembered; "Show intro cards again" needs it.</param>
    /// <param name="onboarding">The tracing tutorial, which "Replay the tutorial" opens.</param>
    /// <remarks>Each play style's scape is picked on the Play hub, where the style is chosen.</remarks>
    public SettingsViewModel(
        ISettingsRepository settingsRepository,
        INavigationService navigation,
        IAudioManager audioManager,
        IThemeService themeService,
        IEffectsSettings effectsSettings,
        IDisplaySettings displaySettings,
        ILogger<SettingsViewModel> logger,
        IIntroCardStore? introCards = null,
        IOnboarding? onboarding = null)
    {
        _settingsRepository = settingsRepository ?? throw new ArgumentNullException(nameof(settingsRepository));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _audioManager = audioManager ?? throw new ArgumentNullException(nameof(audioManager));
        _themeService = themeService ?? throw new ArgumentNullException(nameof(themeService));
        _effectsSettings = effectsSettings ?? throw new ArgumentNullException(nameof(effectsSettings));
        _displaySettings = displaySettings ?? throw new ArgumentNullException(nameof(displaySettings));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _introCards = introCards;
        _onboarding = onboarding;

        _sfxVolume = audioManager.SoundEffects.Volume;
        _musicVolume = audioManager.Music.Volume;

        BackCommand = new RelayCommand(OnBack);
        StylesCommand = new RelayCommand(() => _navigation.NavigateToPreservingCurrent<BoardStylesViewModel>());
        UseSystemThemeCommand = new RelayCommand(() => _ = SelectThemeAsync(ThemePreference.System));
        UseLightThemeCommand = new RelayCommand(() => _ = SelectThemeAsync(ThemePreference.Light));
        UseDarkThemeCommand = new RelayCommand(() => _ = SelectThemeAsync(ThemePreference.Dark));
        UseAutoQualityCommand = new RelayCommand(() => _ = SelectQualityAsync(FxQualityMode.Auto));
        UseHighQualityCommand = new RelayCommand(() => _ = SelectQualityAsync(FxQualityMode.High));
        UseLowQualityCommand = new RelayCommand(() => _ = SelectQualityAsync(FxQualityMode.Low));
        ShowIntroCardsAgainCommand = new RelayCommand(() => _ = ShowIntroCardsAgainAsync(), () => _introCards is not null);
        ReplayTutorialCommand = new RelayCommand(ReplayTutorial, () => _onboarding is not null);

        UseFullscreenCommand = new RelayCommand(() => _ = SelectDisplayAsync(DisplayMode.Fullscreen));
        UseWindowedCommand = new RelayCommand(() => _ = SelectDisplayAsync(DisplayMode.Windowed));
        UseMaximisedCommand = new RelayCommand(() => _ = SelectDisplayAsync(DisplayMode.Maximised));
        UseAutoUiSizeCommand = new RelayCommand(() => _ = SelectUiSizeAsync(UiSize.Auto));
        UseUiSize100Command = new RelayCommand(() => _ = SelectUiSizeAsync(UiSize.Percent100));
        UseUiSize125Command = new RelayCommand(() => _ = SelectUiSizeAsync(UiSize.Percent125));
        UseUiSize150Command = new RelayCommand(() => _ = SelectUiSizeAsync(UiSize.Percent150));

        // F11 and Alt+Enter change the display mode while Settings shows, too.
        _displaySettings.Changed += OnDisplayChanged;

        _ = LoadSettingsAsync();
    }

    /// <summary>
    /// Gets the theme preference currently applied.
    /// </summary>
    public ThemePreference ThemePreference => _themeService.CurrentPreference;

    /// <summary>
    /// Gets a value indicating whether the System theme option is selected.
    /// </summary>
    public bool IsSystemThemeSelected => ThemePreference == ThemePreference.System;

    /// <summary>
    /// Gets a value indicating whether the Light theme option is selected.
    /// </summary>
    public bool IsLightThemeSelected => ThemePreference == ThemePreference.Light;

    /// <summary>
    /// Gets a value indicating whether the Dark theme option is selected.
    /// </summary>
    public bool IsDarkThemeSelected => ThemePreference == ThemePreference.Dark;

    /// <summary>
    /// Gets the command that makes the theme follow the operating system.
    /// </summary>
    public ICommand UseSystemThemeCommand { get; }

    /// <summary>
    /// Gets the command that selects the light theme.
    /// </summary>
    public ICommand UseLightThemeCommand { get; }

    /// <summary>
    /// Gets the command that selects the dark theme.
    /// </summary>
    public ICommand UseDarkThemeCommand { get; }

    /// <summary>
    /// Gets the display mode currently applied.
    /// </summary>
    public DisplayMode DisplayMode => _displaySettings.Mode;

    /// <summary>
    /// Gets a value indicating whether the Fullscreen option is selected.
    /// </summary>
    public bool IsFullscreenSelected => DisplayMode == DisplayMode.Fullscreen;

    /// <summary>
    /// Gets a value indicating whether the Windowed option is selected.
    /// </summary>
    public bool IsWindowedSelected => DisplayMode == DisplayMode.Windowed;

    /// <summary>
    /// Gets a value indicating whether the Maximized option is selected.
    /// </summary>
    public bool IsMaximisedSelected => DisplayMode == DisplayMode.Maximised;

    /// <summary>
    /// Gets the command that shows the game borderless fullscreen.
    /// </summary>
    public ICommand UseFullscreenCommand { get; }

    /// <summary>
    /// Gets the command that shows the game in a window.
    /// </summary>
    public ICommand UseWindowedCommand { get; }

    /// <summary>
    /// Gets the command that shows the game in a maximized window.
    /// </summary>
    public ICommand UseMaximisedCommand { get; }

    /// <summary>
    /// Gets the UI size currently applied.
    /// </summary>
    public UiSize UiSize => _displaySettings.UiSize;

    /// <summary>
    /// Gets a value indicating whether the Auto UI size is selected.
    /// </summary>
    public bool IsAutoUiSizeSelected => UiSize == UiSize.Auto;

    /// <summary>
    /// Gets a value indicating whether the 100% UI size is selected.
    /// </summary>
    public bool IsUiSize100Selected => UiSize == UiSize.Percent100;

    /// <summary>
    /// Gets a value indicating whether the 125% UI size is selected.
    /// </summary>
    public bool IsUiSize125Selected => UiSize == UiSize.Percent125;

    /// <summary>
    /// Gets a value indicating whether the 150% UI size is selected.
    /// </summary>
    public bool IsUiSize150Selected => UiSize == UiSize.Percent150;

    /// <summary>
    /// Gets the command that lets the UI size follow the window.
    /// </summary>
    public ICommand UseAutoUiSizeCommand { get; }

    /// <summary>
    /// Gets the command that shows every screen at 100%.
    /// </summary>
    public ICommand UseUiSize100Command { get; }

    /// <summary>
    /// Gets the command that shows every screen at 125%.
    /// </summary>
    public ICommand UseUiSize125Command { get; }

    /// <summary>
    /// Gets the command that shows every screen at 150%.
    /// </summary>
    public ICommand UseUiSize150Command { get; }

    /// <summary>
    /// Gets the effects-quality preference currently applied.
    /// </summary>
    public FxQualityMode EffectsQuality => _effectsSettings.Quality;

    /// <summary>
    /// Gets a value indicating whether the Auto effects-quality option is selected.
    /// </summary>
    public bool IsAutoQualitySelected => EffectsQuality == FxQualityMode.Auto;

    /// <summary>
    /// Gets a value indicating whether the High effects-quality option is selected.
    /// </summary>
    public bool IsHighQualitySelected => EffectsQuality == FxQualityMode.High;

    /// <summary>
    /// Gets a value indicating whether the Low effects-quality option is selected.
    /// </summary>
    public bool IsLowQualitySelected => EffectsQuality == FxQualityMode.Low;

    /// <summary>
    /// Gets the command that lets the effects quality follow the graphics hardware.
    /// </summary>
    public ICommand UseAutoQualityCommand { get; }

    /// <summary>
    /// Gets the command that selects high effects quality.
    /// </summary>
    public ICommand UseHighQualityCommand { get; }

    /// <summary>
    /// Gets the command that selects low effects quality.
    /// </summary>
    public ICommand UseLowQualityCommand { get; }

    /// <summary>
    /// Gets or sets a value indicating whether reduced motion is on. The change applies immediately and is saved.
    /// </summary>
    public bool IsReducedMotion
    {
        get
        {
            return _effectsSettings.ReducedMotion;
        }

        set
        {
            if (!_disposed && _effectsSettings.ReducedMotion != value)
            {
                _ = SetReducedMotionAsync(value);
            }
        }
    }

    /// <summary>
    /// Gets or sets the SFX volume (0.0-1.0). Returns 0 when muted. A change is heard at once and saved by
    /// <see cref="CommitSfxVolume"/> (the slider's release), not on every step of a drag.
    /// </summary>
    public double SfxVolume
    {
        get
        {
            return _audioManager.SoundEffects.IsMuted ? 0.0 : _sfxVolume;
        }

        set
        {
            if (!_disposed && !_audioManager.SoundEffects.IsMuted)
            {
                double clamped = Math.Clamp(value, 0.0, 1.0);
                if (SetProperty(ref _sfxVolume, clamped))
                {
                    _audioManager.SoundEffects.Volume = (float)_sfxVolume;
                    _sfxVolumeChanged = true;
                    OnPropertyChanged(nameof(SfxVolumeText));
                    OnPropertyChanged(nameof(CanAdjustSfxVolume));
                }
            }
        }
    }

    /// <summary>
    /// Gets the SFX volume as the slider's label shows it, for example "70%".
    /// </summary>
    public string SfxVolumeText => PercentText(SfxVolume);

    /// <summary>
    /// Gets or sets the music volume (0.0-1.0). Returns 0 when muted. A change is heard at once and saved by
    /// <see cref="CommitMusicVolume"/> (the slider's release), not on every step of a drag.
    /// </summary>
    public double MusicVolume
    {
        get
        {
            return _audioManager.Music.IsMuted ? 0.0 : _musicVolume;
        }

        set
        {
            if (!_disposed && !_audioManager.Music.IsMuted)
            {
                double clamped = Math.Clamp(value, 0.0, 1.0);
                if (SetProperty(ref _musicVolume, clamped))
                {
                    _audioManager.Music.Volume = (float)_musicVolume;
                    _musicVolumeChanged = true;
                    OnPropertyChanged(nameof(MusicVolumeText));
                    OnPropertyChanged(nameof(CanAdjustMusicVolume));
                }
            }
        }
    }

    /// <summary>
    /// Gets the music volume as the slider's label shows it, for example "70%".
    /// </summary>
    public string MusicVolumeText => PercentText(MusicVolume);

    /// <summary>
    /// Gets or sets a value indicating whether sound effects are muted. Directly controls the audio player.
    /// </summary>
    public bool IsSfxMuted
    {
        get
        {
            return _audioManager.SoundEffects.IsMuted;
        }

        set
        {
            if (!_disposed && _audioManager.SoundEffects.IsMuted != value)
            {
                _audioManager.SoundEffects.IsMuted = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SfxVolume));
                OnPropertyChanged(nameof(SfxVolumeText));
                OnPropertyChanged(nameof(CanAdjustSfxVolume));
                _ = SaveMuteAsync("SfxMuted", value);
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether music is muted. Directly controls the audio player.
    /// </summary>
    public bool IsMusicMuted
    {
        get
        {
            return _audioManager.Music.IsMuted;
        }

        set
        {
            if (!_disposed && _audioManager.Music.IsMuted != value)
            {
                _audioManager.Music.IsMuted = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(MusicVolume));
                OnPropertyChanged(nameof(MusicVolumeText));
                OnPropertyChanged(nameof(CanAdjustMusicVolume));
                _ = SaveMuteAsync("MusicMuted", value);
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the SFX volume slider can be adjusted.
    /// </summary>
    public bool CanAdjustSfxVolume => !IsSfxMuted;

    /// <summary>
    /// Gets a value indicating whether the music volume slider can be adjusted.
    /// </summary>
    public bool CanAdjustMusicVolume => !IsMusicMuted;

    /// <summary>
    /// Gets the command to go back.
    /// </summary>
    public ICommand BackCommand { get; }

    /// <summary>Gets the action to inspect or equip board styles.</summary>
    public ICommand StylesCommand { get; }

    /// <summary>Gets the command that makes every Arcade intro card show again, the next time its tile appears.</summary>
    public ICommand ShowIntroCardsAgainCommand { get; }

    /// <summary>
    /// Gets the command that plays the tracing tutorial again, coming back to Settings at its end.
    /// </summary>
    public ICommand ReplayTutorialCommand { get; }

    /// <summary>Gets the line under the button: empty, or what pressing it did.</summary>
    public string IntroCardsText
    {
        get => _introCardsText;
        private set => SetProperty(ref _introCardsText, value);
    }

    /// <summary>
    /// Answers Escape as Back.
    /// </summary>
    /// <returns><see langword="true"/> when the screen went back.</returns>
    public bool HandleEscape() => IEscapeHandler.Run(BackCommand);

    /// <summary>
    /// Ends a change of the SFX volume (the slider released, or a key step): saves the volume once if it changed, and
    /// plays the click sample at the new volume so the player hears it.
    /// </summary>
    public void CommitSfxVolume()
    {
        if (_disposed)
        {
            return;
        }

        SaveSfxVolumeIfChanged();
        if (!_audioManager.SoundEffects.IsMuted)
        {
            _audioManager.SoundEffects.Play(SoundEffect.ButtonClick);
        }
    }

    /// <summary>
    /// Ends a change of the music volume (the slider released, or a key step): saves the volume once if it changed.
    /// </summary>
    public void CommitMusicVolume()
    {
        if (!_disposed)
        {
            SaveMusicVolumeIfChanged();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        // A change still in hand (the screen left mid-drag) is kept.
        SaveSfxVolumeIfChanged();
        SaveMusicVolumeIfChanged();
        _displaySettings.Changed -= OnDisplayChanged;
        _disposed = true;
    }

    private static string PercentText(double volume) =>
        string.Create(CultureInfo.InvariantCulture, $"{Math.Round(volume * 100):0}%");

    private void SaveSfxVolumeIfChanged()
    {
        if (_sfxVolumeChanged)
        {
            _sfxVolumeChanged = false;
            _ = SaveSettingAsync("SfxVolume", _sfxVolume);
        }
    }

    private void SaveMusicVolumeIfChanged()
    {
        if (_musicVolumeChanged)
        {
            _musicVolumeChanged = false;
            _ = SaveSettingAsync("MusicVolume", _musicVolume);
        }
    }

    private void OnDisplayChanged(object? sender, EventArgs e)
    {
        RaiseDisplaySelectionChanged();
        RaiseUiSizeSelectionChanged();
    }

    private async Task SelectDisplayAsync(DisplayMode mode)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            // The mode applies synchronously (the window follows the change event) before the save starts.
            Task save = _displaySettings.SetModeAsync(mode);
            RaiseDisplaySelectionChanged();
            await save.ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error applying display mode {Mode}", mode);
            RaiseDisplaySelectionChanged();
        }
    }

    private async Task SelectUiSizeAsync(UiSize size)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            Task save = _displaySettings.SetUiSizeAsync(size);
            RaiseUiSizeSelectionChanged();
            await save.ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error applying UI size {Size}", size);
            RaiseUiSizeSelectionChanged();
        }
    }

    private void RaiseDisplaySelectionChanged()
    {
        OnPropertyChanged(nameof(DisplayMode));
        OnPropertyChanged(nameof(IsFullscreenSelected));
        OnPropertyChanged(nameof(IsWindowedSelected));
        OnPropertyChanged(nameof(IsMaximisedSelected));
    }

    private void RaiseUiSizeSelectionChanged()
    {
        OnPropertyChanged(nameof(UiSize));
        OnPropertyChanged(nameof(IsAutoUiSizeSelected));
        OnPropertyChanged(nameof(IsUiSize100Selected));
        OnPropertyChanged(nameof(IsUiSize125Selected));
        OnPropertyChanged(nameof(IsUiSize150Selected));
    }

    private async Task LoadSettingsAsync()
    {
        try
        {
            string? sfx = await _settingsRepository.GetAsync("SfxVolume").ConfigureAwait(true);
            if (sfx != null && double.TryParse(sfx, CultureInfo.InvariantCulture, out double sv))
            {
                _sfxVolume = Math.Clamp(sv, 0.0, 1.0);
                OnPropertyChanged(nameof(SfxVolume));
                OnPropertyChanged(nameof(SfxVolumeText));
            }

            string? music = await _settingsRepository.GetAsync("MusicVolume").ConfigureAwait(true);
            if (music != null && double.TryParse(music, CultureInfo.InvariantCulture, out double mv))
            {
                _musicVolume = Math.Clamp(mv, 0.0, 1.0);
                OnPropertyChanged(nameof(MusicVolume));
                OnPropertyChanged(nameof(MusicVolumeText));
            }

            // Mute state is read from the singleton audio players in the constructor.
            // No need to load from DB here -- the singleton is the source of truth.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error loading settings");
        }
    }

    private async Task SaveSettingAsync(string key, double value)
    {
        try
        {
            await _settingsRepository.SetAsync(key, value.ToString(CultureInfo.InvariantCulture)).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error saving setting {Key}", key);
        }
    }

    private async Task SelectThemeAsync(ThemePreference preference)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            // The service applies the theme synchronously before it starts saving, so the selection
            // updates immediately; the save completes in the background.
            Task save = _themeService.SetPreferenceAsync(preference);
            RaiseThemeSelectionChanged();
            await save.ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error applying theme {Preference}", preference);
            RaiseThemeSelectionChanged();
        }
    }

    private async Task SelectQualityAsync(FxQualityMode quality)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            // The quality applies synchronously before the save starts, so the selection updates immediately.
            Task save = _effectsSettings.SetQualityAsync(quality);
            RaiseQualitySelectionChanged();
            await save.ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error applying effects quality {Quality}", quality);
            RaiseQualitySelectionChanged();
        }
    }

    private async Task SetReducedMotionAsync(bool enabled)
    {
        try
        {
            // Reduced motion applies synchronously before the save starts, so the check box updates immediately.
            Task save = _effectsSettings.SetReducedMotionAsync(enabled);
            OnPropertyChanged(nameof(IsReducedMotion));
            await save.ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error saving reduced motion {Enabled}", enabled);
            OnPropertyChanged(nameof(IsReducedMotion));
        }
    }

    private void RaiseQualitySelectionChanged()
    {
        OnPropertyChanged(nameof(EffectsQuality));
        OnPropertyChanged(nameof(IsAutoQualitySelected));
        OnPropertyChanged(nameof(IsHighQualitySelected));
        OnPropertyChanged(nameof(IsLowQualitySelected));
    }

    private void RaiseThemeSelectionChanged()
    {
        OnPropertyChanged(nameof(ThemePreference));
        OnPropertyChanged(nameof(IsSystemThemeSelected));
        OnPropertyChanged(nameof(IsLightThemeSelected));
        OnPropertyChanged(nameof(IsDarkThemeSelected));
    }

    private async Task SaveMuteAsync(string key, bool value)
    {
        try
        {
            await _settingsRepository.SetAsync(key, value.ToString()).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Error saving mute setting {Key}", key);
        }
    }

    private async Task ShowIntroCardsAgainAsync()
    {
        if (_introCards is null)
        {
            return;
        }

        try
        {
            await _introCards.ResetAsync().ConfigureAwait(true);
            IntroCardsText = "Each tile's intro card will show again.";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Couldn't reset the Arcade's intro cards");
            IntroCardsText = "The intro cards couldn't be reset. Please try again.";
        }
    }

    private void OnBack()
    {
        if (!_navigation.GoBack())
        {
            _navigation.NavigateTo<MainMenuViewModel>();
        }
    }

    private void ReplayTutorial()
    {
        _onboarding?.Request(null, TutorialReturn.Settings);
        _navigation.NavigateTo<TutorialViewModel>();
    }
}
