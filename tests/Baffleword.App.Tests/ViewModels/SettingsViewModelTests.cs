// <copyright file="SettingsViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Arcade;
using Baffleword.Core.Repositories;
using Baffleword.Fx;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

public sealed class SettingsViewModelTests
{
    private readonly Mock<ISettingsRepository> _settingsRepo = new();
    private readonly Mock<INavigationService> _navigation = new();
    private readonly Mock<IAudioManager> _audioManager = new();
    private readonly Mock<ISoundEffectPlayer> _sfxPlayer = new();
    private readonly Mock<IMusicPlayer> _musicPlayer = new();
    private readonly Mock<IThemeService> _themeService = new();
    private readonly Mock<IEffectsSettings> _effectsSettings = new();
    private readonly Mock<IDisplaySettings> _displaySettings = new();

    public SettingsViewModelTests()
    {
        _audioManager.Setup(a => a.SoundEffects).Returns(_sfxPlayer.Object);
        _audioManager.Setup(a => a.Music).Returns(_musicPlayer.Object);
        _settingsRepo.Setup(r => r.GetAsync(It.IsAny<string>())).ReturnsAsync((string?)null);
    }

    [Fact]
    public void Constructor_ThrowsOnNullSettingsRepository()
    {
        var act = () => new SettingsViewModel(null!, _navigation.Object, _audioManager.Object, _themeService.Object, _effectsSettings.Object, _displaySettings.Object, NullLogger<SettingsViewModel>.Instance);
        act.Should().Throw<ArgumentNullException>().WithParameterName("settingsRepository");
    }

    [Fact]
    public void Constructor_ThrowsOnNullNavigation()
    {
        var act = () => new SettingsViewModel(_settingsRepo.Object, null!, _audioManager.Object, _themeService.Object, _effectsSettings.Object, _displaySettings.Object, NullLogger<SettingsViewModel>.Instance);
        act.Should().Throw<ArgumentNullException>().WithParameterName("navigation");
    }

    [Fact]
    public void Constructor_ThrowsOnNullAudioManager()
    {
        var act = () => new SettingsViewModel(_settingsRepo.Object, _navigation.Object, null!, _themeService.Object, _effectsSettings.Object, _displaySettings.Object, NullLogger<SettingsViewModel>.Instance);
        act.Should().Throw<ArgumentNullException>().WithParameterName("audioManager");
    }

    [Fact]
    public void DefaultValues_ReadFromAudioManager()
    {
        _sfxPlayer.Setup(p => p.Volume).Returns(0.6f);
        _musicPlayer.Setup(p => p.Volume).Returns(0.4f);

        using var sut = CreateSut();

        sut.SfxVolume.Should().BeApproximately(0.6, 0.01);
        sut.MusicVolume.Should().BeApproximately(0.4, 0.01);
    }

    [Fact]
    public void SfxVolume_ClampsToRange()
    {
        using var sut = CreateSut();
        sut.SfxVolume = -0.5;
        sut.SfxVolume.Should().Be(0.0);

        sut.SfxVolume = 2.0;
        sut.SfxVolume.Should().Be(1.0);
    }

    [Fact]
    public void MusicVolume_ClampsToRange()
    {
        using var sut = CreateSut();
        sut.MusicVolume = -0.5;
        sut.MusicVolume.Should().Be(0.0);

        sut.MusicVolume = 2.0;
        sut.MusicVolume.Should().Be(1.0);
    }

    [Fact]
    public void SfxVolume_UpdatesAudioManagerLive()
    {
        using var sut = CreateSut();
        sut.SfxVolume = 0.3;
        _sfxPlayer.VerifySet(p => p.Volume = 0.3f, Times.Once());
    }

    [Fact]
    public void MusicVolume_UpdatesAudioManagerLive()
    {
        using var sut = CreateSut();
        sut.MusicVolume = 0.7;
        _musicPlayer.VerifySet(p => p.Volume = 0.7f, Times.Once());
    }

    [Fact]
    public void BackCommand_UsesGoBackFirst()
    {
        _navigation.Setup(n => n.GoBack()).Returns(true);
        using var sut = CreateSut();
        sut.BackCommand.Execute(null);
        _navigation.Verify(n => n.GoBack(), Times.Once);
        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Never);
    }

    [Fact]
    public void BackCommand_FallsBackToMainMenu()
    {
        _navigation.Setup(n => n.GoBack()).Returns(false);
        using var sut = CreateSut();
        sut.BackCommand.Execute(null);
        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Once);
    }

    [Fact]
    public void ADragOfTheSfxSlider_IsHeardAtOnce_AndSavedOnce_WhenItIsLetGo_WithTheClickSample()
    {
        _settingsRepo.Setup(r => r.SetAsync(It.IsAny<string>(), It.IsAny<string>())).Returns(Task.CompletedTask);
        using var sut = CreateSut();

        // A drag: the slider moves through several values before it is let go.
        foreach (double step in new[] { 0.55, 0.5, 0.45, 0.6 })
        {
            sut.SfxVolume = step;
        }

        _sfxPlayer.VerifySet(p => p.Volume = 0.45f, Times.Once(), "each step is heard as the slider moves");
        _settingsRepo.Verify(r => r.SetAsync("SfxVolume", It.IsAny<string>()), Times.Never, "nothing is saved mid-drag");
        sut.SfxVolumeText.Should().Be("60%");

        sut.CommitSfxVolume();

        _settingsRepo.Verify(r => r.SetAsync("SfxVolume", "0.6"), Times.Once);
        _settingsRepo.Verify(r => r.SetAsync("SfxVolume", It.IsAny<string>()), Times.Once);
        _sfxPlayer.Verify(p => p.Play(SoundEffect.ButtonClick), Times.Once, "letting go plays the click at the new volume");
    }

    [Fact]
    public void ADragOfTheMusicSlider_IsSavedOnce_WhenItIsLetGo_WithoutAClick()
    {
        _settingsRepo.Setup(r => r.SetAsync(It.IsAny<string>(), It.IsAny<string>())).Returns(Task.CompletedTask);
        using var sut = CreateSut();

        sut.MusicVolume = 0.2;
        sut.MusicVolume = 0.4;
        _settingsRepo.Verify(r => r.SetAsync("MusicVolume", It.IsAny<string>()), Times.Never);
        sut.MusicVolumeText.Should().Be("40%");

        sut.CommitMusicVolume();
        sut.CommitMusicVolume();

        _settingsRepo.Verify(r => r.SetAsync("MusicVolume", "0.4"), Times.Once, "a second release with no change saves nothing");
        _sfxPlayer.Verify(p => p.Play(It.IsAny<SoundEffect>()), Times.Never);
    }

    [Fact]
    public void LeavingSettingsMidDrag_StillSavesTheVolume()
    {
        _settingsRepo.Setup(r => r.SetAsync(It.IsAny<string>(), It.IsAny<string>())).Returns(Task.CompletedTask);
        var sut = CreateSut();
        sut.SfxVolume = 0.25;

        sut.Dispose();

        _settingsRepo.Verify(r => r.SetAsync("SfxVolume", "0.25"), Times.Once);
    }

    [Fact]
    public void ReleasingAMutedSfxSlider_PlaysNoClick()
    {
        _sfxPlayer.SetupGet(p => p.IsMuted).Returns(true);
        using var sut = CreateSut();

        sut.CommitSfxVolume();

        _sfxPlayer.Verify(p => p.Play(It.IsAny<SoundEffect>()), Times.Never);
    }

    [Fact]
    public async Task ACommittedVolume_SurvivesARestart_OnTheRealSettingsTable()
    {
        using var sqlite = new SqliteSettings();
        using (var first = new SettingsViewModel(await sqlite.OpenAsync(), _navigation.Object, _audioManager.Object, _themeService.Object, _effectsSettings.Object, _displaySettings.Object, NullLogger<SettingsViewModel>.Instance))
        {
            first.SfxVolume = 0.35;
            first.MusicVolume = 0.65;
            first.CommitSfxVolume();
            first.CommitMusicVolume();
        }

        Baffleword.Data.Repositories.SettingsRepository store = await sqlite.OpenAsync();

        (await store.GetAsync("SfxVolume")).Should().Be("0.35");
        (await store.GetAsync("MusicVolume")).Should().Be("0.65");
    }

    [Fact]
    public async Task TheDisplaySection_ShowsAndChoosesTheModeAndTheUiSize_AndFollowsF11()
    {
        var display = new DisplaySettings(new InMemorySettingsRepository(), NullLogger<DisplaySettings>.Instance);
        using var sut = new SettingsViewModel(_settingsRepo.Object, _navigation.Object, _audioManager.Object, _themeService.Object, _effectsSettings.Object, display, NullLogger<SettingsViewModel>.Instance);
        sut.IsFullscreenSelected.Should().BeTrue("fullscreen is the first-run mode");
        sut.IsAutoUiSizeSelected.Should().BeTrue();
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        sut.UseMaximisedCommand.Execute(null);
        sut.UseUiSize150Command.Execute(null);

        display.Mode.Should().Be(DisplayMode.Maximised);
        display.UiSize.Should().Be(UiSize.Percent150);
        sut.IsMaximisedSelected.Should().BeTrue();
        sut.IsFullscreenSelected.Should().BeFalse();
        sut.IsUiSize150Selected.Should().BeTrue();
        changed.Should().Contain([nameof(SettingsViewModel.IsMaximisedSelected), nameof(SettingsViewModel.IsUiSize150Selected)]);

        // F11 while Settings shows: the selection follows.
        changed.Clear();
        await display.ToggleFullscreenAsync();
        sut.IsFullscreenSelected.Should().BeTrue();
        changed.Should().Contain(nameof(SettingsViewModel.IsFullscreenSelected));
    }

    [Fact]
    public void Constructor_ThrowsOnNullDisplaySettings()
    {
        var act = () => new SettingsViewModel(_settingsRepo.Object, _navigation.Object, _audioManager.Object, _themeService.Object, _effectsSettings.Object, null!, NullLogger<SettingsViewModel>.Instance);
        act.Should().Throw<ArgumentNullException>().WithParameterName("displaySettings");
    }

    [Fact]
    public async Task LoadSettings_PopulatesFromRepository()
    {
        _settingsRepo.Setup(r => r.GetAsync("SfxVolume")).ReturnsAsync("0.3");
        _settingsRepo.Setup(r => r.GetAsync("MusicVolume")).ReturnsAsync("0.9");

        using var sut = CreateSut();

        // Allow the constructor's async load to complete
        await Task.Delay(200, TestContext.Current.CancellationToken);

        sut.SfxVolume.Should().Be(0.3);
        sut.MusicVolume.Should().Be(0.9);
    }

    [Fact]
    public async Task LoadSettings_DoesNotChangeAudioForVolume()
    {
        _sfxPlayer.Setup(p => p.Volume).Returns(0.8f);
        _musicPlayer.Setup(p => p.Volume).Returns(0.5f);
        _settingsRepo.Setup(r => r.GetAsync("SfxVolume")).ReturnsAsync("0.3");
        _settingsRepo.Setup(r => r.GetAsync("MusicVolume")).ReturnsAsync("0.9");

        _sfxPlayer.Invocations.Clear();
        _musicPlayer.Invocations.Clear();

        using var sut = CreateSut();
        await Task.Delay(200, TestContext.Current.CancellationToken);

        _sfxPlayer.VerifySet(p => p.Volume = It.IsAny<float>(), Times.Never());
        _musicPlayer.VerifySet(p => p.Volume = It.IsAny<float>(), Times.Never());
    }

    [Fact]
    public void Constructor_ReadsIsMutedFromAudioPlayers()
    {
        _sfxPlayer.Setup(p => p.IsMuted).Returns(true);
        _musicPlayer.Setup(p => p.IsMuted).Returns(true);

        using var sut = CreateSut();

        sut.IsSfxMuted.Should().BeTrue();
        sut.IsMusicMuted.Should().BeTrue();
    }

    [Fact]
    public void CanAdjustVolume_ReturnsFalseWhenMuted()
    {
        _sfxPlayer.Setup(p => p.IsMuted).Returns(true);
        _musicPlayer.Setup(p => p.IsMuted).Returns(true);

        using var sut = CreateSut();

        sut.CanAdjustSfxVolume.Should().BeFalse();
        sut.CanAdjustMusicVolume.Should().BeFalse();
    }

    [Fact]
    public void IsSfxMuted_SetsAudioPlayerDirectly()
    {
        _sfxPlayer.SetupProperty(p => p.IsMuted);
        using var sut = CreateSut();

        sut.IsSfxMuted = true;
        _sfxPlayer.VerifySet(p => p.IsMuted = true);

        sut.IsSfxMuted = false;
        _sfxPlayer.VerifySet(p => p.IsMuted = false);
    }

    [Fact]
    public void IsMusicMuted_SetsAudioPlayerDirectly()
    {
        _musicPlayer.SetupProperty(p => p.IsMuted);
        using var sut = CreateSut();

        sut.IsMusicMuted = true;
        _musicPlayer.VerifySet(p => p.IsMuted = true);

        sut.IsMusicMuted = false;
        _musicPlayer.VerifySet(p => p.IsMuted = false);
    }

    [Fact]
    public void SfxVolume_ReturnsZeroWhenMuted()
    {
        _sfxPlayer.Setup(p => p.Volume).Returns(0.7f);
        _sfxPlayer.Setup(p => p.IsMuted).Returns(true);

        using var sut = CreateSut();

        sut.SfxVolume.Should().Be(0.0);
    }

    [Fact]
    public void MusicVolume_ReturnsZeroWhenMuted()
    {
        _musicPlayer.Setup(p => p.Volume).Returns(0.5f);
        _musicPlayer.Setup(p => p.IsMuted).Returns(true);

        using var sut = CreateSut();

        sut.MusicVolume.Should().Be(0.0);
    }

    [Fact]
    public void SfxVolume_IgnoresSetWhenMuted()
    {
        _sfxPlayer.Setup(p => p.IsMuted).Returns(true);
        using var sut = CreateSut();
        _sfxPlayer.Invocations.Clear();

        sut.SfxVolume = 0.9;
        _sfxPlayer.VerifySet(p => p.Volume = It.IsAny<float>(), Times.Never());
    }

    [Fact]
    public void Constructor_ThrowsOnNullThemeService()
    {
        var act = () => new SettingsViewModel(_settingsRepo.Object, _navigation.Object, _audioManager.Object, null!, _effectsSettings.Object, _displaySettings.Object, NullLogger<SettingsViewModel>.Instance);
        act.Should().Throw<ArgumentNullException>().WithParameterName("themeService");
    }

    [Fact]
    public void Constructor_ThrowsOnNullEffectsSettings()
    {
        var act = () => new SettingsViewModel(_settingsRepo.Object, _navigation.Object, _audioManager.Object, _themeService.Object, null!, _displaySettings.Object, NullLogger<SettingsViewModel>.Instance);
        act.Should().Throw<ArgumentNullException>().WithParameterName("effectsSettings");
    }

    [Theory]
    [InlineData(FxQualityMode.Auto, true, false, false)]
    [InlineData(FxQualityMode.High, false, true, false)]
    [InlineData(FxQualityMode.Low, false, false, true)]
    public void EffectsQualitySelection_ReflectsTheAppliedPreference(FxQualityMode applied, bool auto, bool high, bool low)
    {
        _effectsSettings.SetupGet(e => e.Quality).Returns(applied);

        using var sut = CreateSut();

        sut.EffectsQuality.Should().Be(applied);
        sut.IsAutoQualitySelected.Should().Be(auto);
        sut.IsHighQualitySelected.Should().Be(high);
        sut.IsLowQualitySelected.Should().Be(low);
    }

    [Fact]
    public void EffectsCommands_ApplyToTheEffectsServiceAndSaveImmediately()
    {
        // The real effects settings against a recording effects service: the toggle and the quality buttons apply
        // to the effects (and through them every layer) at once, and persist.
        var effects = new RecordingFxService();
        _settingsRepo.Setup(r => r.SetAsync(It.IsAny<string>(), It.IsAny<string>())).Returns(Task.CompletedTask);
        var effectsSettings = new EffectsSettings(_settingsRepo.Object, effects, NullLogger<EffectsSettings>.Instance);
        using var sut = new SettingsViewModel(_settingsRepo.Object, _navigation.Object, _audioManager.Object, _themeService.Object, effectsSettings, _displaySettings.Object, NullLogger<SettingsViewModel>.Instance);
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        sut.IsReducedMotion = true;
        sut.UseLowQualityCommand.Execute(null);

        sut.IsReducedMotion.Should().BeTrue();
        effects.ReducedMotion.Should().BeTrue();
        _settingsRepo.Verify(r => r.SetAsync(EffectsSettings.ReducedMotionKey, "True"), Times.Once);
        sut.IsLowQualitySelected.Should().BeTrue();
        sut.IsAutoQualitySelected.Should().BeFalse();
        effects.QualityMode.Should().Be(FxQualityMode.Low);
        _settingsRepo.Verify(r => r.SetAsync(EffectsSettings.QualityKey, "Low"), Times.Once);
        changed.Should().Contain([nameof(SettingsViewModel.IsReducedMotion), nameof(SettingsViewModel.IsLowQualitySelected), nameof(SettingsViewModel.IsAutoQualitySelected)]);

        sut.IsReducedMotion = false;
        sut.UseHighQualityCommand.Execute(null);

        effects.ReducedMotion.Should().BeFalse();
        effects.QualityMode.Should().Be(FxQualityMode.High);
        _settingsRepo.Verify(r => r.SetAsync(EffectsSettings.ReducedMotionKey, "False"), Times.Once);
        _settingsRepo.Verify(r => r.SetAsync(EffectsSettings.QualityKey, "High"), Times.Once);
        effects.CommandsOf<SetReducedMotionCommand>().Select(c => c.IsEnabled).Should().Equal(true, false);
    }

    [Fact]
    public void ReducedMotion_SaveFailure_IsLoggedNotThrown()
    {
        _effectsSettings.Setup(e => e.SetReducedMotionAsync(true)).ThrowsAsync(new InvalidOperationException("disk full"));
        using var sut = CreateSut();

        var act = () => sut.IsReducedMotion = true;

        act.Should().NotThrow();
        _effectsSettings.Verify(e => e.SetReducedMotionAsync(true), Times.Once);
    }

    [Fact]
    public void EffectsSettings_AfterDispose_AreIgnored()
    {
        var sut = CreateSut();
        sut.Dispose();

        sut.IsReducedMotion = true;
        sut.UseLowQualityCommand.Execute(null);

        _effectsSettings.Verify(e => e.SetReducedMotionAsync(It.IsAny<bool>()), Times.Never);
        _effectsSettings.Verify(e => e.SetQualityAsync(It.IsAny<FxQualityMode>()), Times.Never);
    }

    [Theory]
    [InlineData(ThemePreference.System, true, false, false)]
    [InlineData(ThemePreference.Light, false, true, false)]
    [InlineData(ThemePreference.Dark, false, false, true)]
    public void ThemeSelection_ReflectsTheAppliedPreference(ThemePreference applied, bool system, bool light, bool dark)
    {
        _themeService.SetupGet(t => t.CurrentPreference).Returns(applied);

        using var sut = CreateSut();

        sut.ThemePreference.Should().Be(applied);
        sut.IsSystemThemeSelected.Should().Be(system);
        sut.IsLightThemeSelected.Should().Be(light);
        sut.IsDarkThemeSelected.Should().Be(dark);
    }

    [Fact]
    public void ThemeCommands_ApplyAndSaveTheChoiceImmediately()
    {
        // The real theme service against a fake application, end to end from the selector.
        var target = new FakeThemeVariantTarget();
        _settingsRepo.Setup(r => r.SetAsync(It.IsAny<string>(), It.IsAny<string>())).Returns(Task.CompletedTask);
        var themeService = new ThemeService(_settingsRepo.Object, target, NullLogger<ThemeService>.Instance);
        using var sut = new SettingsViewModel(_settingsRepo.Object, _navigation.Object, _audioManager.Object, themeService, _effectsSettings.Object, _displaySettings.Object, NullLogger<SettingsViewModel>.Instance);
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        sut.UseDarkThemeCommand.Execute(null);

        target.RequestedThemeVariant.Should().Be(ThemeVariant.Dark);
        sut.IsDarkThemeSelected.Should().BeTrue();
        sut.IsSystemThemeSelected.Should().BeFalse();
        changed.Should().Contain([nameof(SettingsViewModel.IsDarkThemeSelected), nameof(SettingsViewModel.IsSystemThemeSelected)]);
        _settingsRepo.Verify(r => r.SetAsync("Theme", "Dark"), Times.Once);

        sut.UseLightThemeCommand.Execute(null);
        target.RequestedThemeVariant.Should().Be(ThemeVariant.Light);
        _settingsRepo.Verify(r => r.SetAsync("Theme", "Light"), Times.Once);

        sut.UseSystemThemeCommand.Execute(null);
        target.RequestedThemeVariant.Should().Be(ThemeVariant.Default);
        sut.IsSystemThemeSelected.Should().BeTrue();
        _settingsRepo.Verify(r => r.SetAsync("Theme", "System"), Times.Once);
    }

    [Fact]
    public void ThemeCommand_SaveFailure_IsLoggedNotThrown()
    {
        _themeService.Setup(t => t.SetPreferenceAsync(ThemePreference.Dark)).ThrowsAsync(new InvalidOperationException("disk full"));
        using var sut = CreateSut();

        var act = () => sut.UseDarkThemeCommand.Execute(null);

        act.Should().NotThrow();
        _themeService.Verify(t => t.SetPreferenceAsync(ThemePreference.Dark), Times.Once);
    }

    [Fact]
    public void ThemeCommand_AfterDispose_DoesNothing()
    {
        var sut = CreateSut();
        sut.Dispose();

        sut.UseDarkThemeCommand.Execute(null);

        _themeService.Verify(t => t.SetPreferenceAsync(It.IsAny<ThemePreference>()), Times.Never);
    }

    [Fact]
    public void ShowIntroCardsAgain_ResetsTheCardsSeen_AndSaysSo()
    {
        var cards = new Mock<IIntroCardStore>();
        cards.Setup(store => store.ResetAsync()).Returns(Task.CompletedTask);
        using var sut = CreateSut(cards.Object);

        sut.ShowIntroCardsAgainCommand.Execute(null);

        cards.Verify(store => store.ResetAsync(), Times.Once);
        sut.IntroCardsText.Should().Be("Each tile's intro card will show again.");
    }

    [Fact]
    public void ShowIntroCardsAgain_WhenTheResetFails_SaysSo_AndDoesntThrow()
    {
        var cards = new Mock<IIntroCardStore>();
        cards.Setup(store => store.ResetAsync()).ThrowsAsync(new InvalidOperationException("disk full"));
        using var sut = CreateSut(cards.Object);

        var act = () => sut.ShowIntroCardsAgainCommand.Execute(null);

        act.Should().NotThrow();
        sut.IntroCardsText.Should().Be("The intro cards couldn't be reset. Please try again.");
    }

    [Fact]
    public void ShowIntroCardsAgain_WithNoStore_IsDisabled()
    {
        using var sut = CreateSut();

        sut.ShowIntroCardsAgainCommand.CanExecute(null).Should().BeFalse();
    }

    private SettingsViewModel CreateSut(IIntroCardStore? introCards = null) =>
        new(_settingsRepo.Object, _navigation.Object, _audioManager.Object, _themeService.Object, _effectsSettings.Object, _displaySettings.Object, NullLogger<SettingsViewModel>.Instance, introCards);

    private sealed class FakeThemeVariantTarget : IThemeVariantTarget
    {
        public ThemeVariant? RequestedThemeVariant { get; set; }
    }
}
