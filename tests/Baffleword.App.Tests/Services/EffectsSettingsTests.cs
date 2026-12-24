// <copyright file="EffectsSettingsTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.Core.Repositories;
using Baffleword.Fx;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The reduced-motion and effects-quality preferences persist through the settings repository and reach the effects
/// service at start-up and on every change.
/// </summary>
public sealed class EffectsSettingsTests
{
    private readonly InMemorySettings _settings = new();
    private readonly RecordingFxService _effects = new();

    [Fact]
    public void Constructor_ThrowsOnNullDependencies()
    {
        ISettingsRepository settings = new Mock<ISettingsRepository>().Object;
        ((Action)(() => _ = new EffectsSettings(null!, _effects, NullLogger<EffectsSettings>.Instance))).Should().Throw<ArgumentNullException>().WithParameterName("settingsRepository");
        ((Action)(() => _ = new EffectsSettings(settings, null!, NullLogger<EffectsSettings>.Instance))).Should().Throw<ArgumentNullException>().WithParameterName("effects");
        ((Action)(() => _ = new EffectsSettings(settings, _effects, null!))).Should().Throw<ArgumentNullException>().WithParameterName("logger");
    }

    [Theory]
    [InlineData("True", "High", true, FxQualityMode.High)]
    [InlineData("False", "Low", false, FxQualityMode.Low)]
    [InlineData(" true ", " auto ", true, FxQualityMode.Auto)]
    public async Task LoadAsync_AppliesTheStoredPreferences_ToTheEffects(string motion, string quality, bool expectedMotion, FxQualityMode expectedQuality)
    {
        _settings.Values[EffectsSettings.ReducedMotionKey] = motion;
        _settings.Values[EffectsSettings.QualityKey] = quality;
        EffectsSettings sut = CreateSut();

        await sut.LoadAsync();

        sut.ReducedMotion.Should().Be(expectedMotion);
        sut.Quality.Should().Be(expectedQuality);
        _effects.ReducedMotion.Should().Be(expectedMotion);
        _effects.QualityMode.Should().Be(expectedQuality);
        _effects.CommandsOf<SetReducedMotionCommand>().Should().ContainSingle().Which.IsEnabled.Should().Be(expectedMotion);
        _effects.CommandsOf<SetQualityCommand>().Should().ContainSingle().Which.Mode.Should().Be(expectedQuality);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("maybe", "Ultra")]
    [InlineData("1", "2")]
    [InlineData("", " ")]
    public async Task LoadAsync_MissingOrUnknownValues_ApplyTheDefaults(string? motion, string? quality)
    {
        if (motion is not null)
        {
            _settings.Values[EffectsSettings.ReducedMotionKey] = motion;
        }

        if (quality is not null)
        {
            _settings.Values[EffectsSettings.QualityKey] = quality;
        }

        EffectsSettings sut = CreateSut();

        await sut.LoadAsync();

        sut.ReducedMotion.Should().BeFalse();
        sut.Quality.Should().Be(FxQualityMode.Auto);
        _effects.CommandsOf<SetReducedMotionCommand>().Should().ContainSingle().Which.IsEnabled.Should().BeFalse();
        _effects.CommandsOf<SetQualityCommand>().Should().ContainSingle().Which.Mode.Should().Be(FxQualityMode.Auto);
    }

    [Fact]
    public async Task LoadAsync_StorageFailure_AppliesTheDefaults_WithoutThrowing()
    {
        var failing = new Mock<ISettingsRepository>();
        failing.Setup(r => r.GetAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("locked"));
        var sut = new EffectsSettings(failing.Object, _effects, NullLogger<EffectsSettings>.Instance);

        Func<Task> act = sut.LoadAsync;

        await act.Should().NotThrowAsync();
        _effects.ReducedMotion.Should().BeFalse();
        _effects.QualityMode.Should().Be(FxQualityMode.Auto);
    }

    [Fact]
    public async Task SetReducedMotionAsync_AppliesImmediately_AndPersists()
    {
        EffectsSettings sut = CreateSut();

        await sut.SetReducedMotionAsync(true);

        sut.ReducedMotion.Should().BeTrue();
        _effects.ReducedMotion.Should().BeTrue();
        _settings.Values[EffectsSettings.ReducedMotionKey].Should().Be("True");

        await sut.SetReducedMotionAsync(false);

        _effects.ReducedMotion.Should().BeFalse();
        _settings.Values[EffectsSettings.ReducedMotionKey].Should().Be("False");
    }

    [Theory]
    [InlineData(FxQualityMode.Auto)]
    [InlineData(FxQualityMode.High)]
    [InlineData(FxQualityMode.Low)]
    public async Task SetQualityAsync_AppliesImmediately_AndPersists(FxQualityMode quality)
    {
        EffectsSettings sut = CreateSut();

        await sut.SetQualityAsync(quality);

        sut.Quality.Should().Be(quality);
        _effects.QualityMode.Should().Be(quality);
        _settings.Values[EffectsSettings.QualityKey].Should().Be(quality.ToString());
    }

    [Fact]
    public async Task SetQualityAsync_RejectsUndefinedValues()
    {
        EffectsSettings sut = CreateSut();

        Func<Task> act = () => sut.SetQualityAsync((FxQualityMode)42);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
        _settings.Values.Should().NotContainKey(EffectsSettings.QualityKey);
    }

    [Fact]
    public async Task SavedPreferences_RoundTrip_ThroughANewSession()
    {
        await CreateSut().SetReducedMotionAsync(true);
        await CreateSut().SetQualityAsync(FxQualityMode.Low);
        var nextSession = new RecordingFxService();
        var reloaded = new EffectsSettings(_settings, nextSession, NullLogger<EffectsSettings>.Instance);

        await reloaded.LoadAsync();

        nextSession.ReducedMotion.Should().BeTrue();
        nextSession.QualityMode.Should().Be(FxQualityMode.Low);
    }

    /// <summary>
    /// With no stored choice, reduced motion follows the platform's setting (Windows' animation effects,
    /// macOS's Reduce motion, GNOME's animations).
    /// </summary>
    /// <param name="platformReduces">Whether the platform asks for reduced motion.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WithNoStoredChoice_ReducedMotionFollowsThePlatform(bool platformReduces)
    {
        var sut = new EffectsSettings(_settings, _effects, NullLogger<EffectsSettings>.Instance, new FixedPlatformMotion(platformReduces));

        await sut.LoadAsync();

        sut.ReducedMotion.Should().Be(platformReduces);
        _effects.ReducedMotion.Should().Be(platformReduces);
        _settings.Values.Should().NotContainKey(EffectsSettings.ReducedMotionKey, "following the platform isn't a choice of the player's; it keeps following it");
    }

    /// <summary>
    /// A stored choice always wins over the platform's, either way, and the toggle applies at once.
    /// </summary>
    /// <param name="stored">The player's stored choice.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AStoredChoice_WinsOverThePlatform(bool stored)
    {
        await CreateSut().SetReducedMotionAsync(stored);
        var sut = new EffectsSettings(_settings, _effects, NullLogger<EffectsSettings>.Instance, new FixedPlatformMotion(!stored));

        await sut.LoadAsync();
        sut.ReducedMotion.Should().Be(stored);

        await sut.SetReducedMotionAsync(!stored);
        sut.ReducedMotion.Should().Be(!stored, "the toggle still applies at once");
        _effects.ReducedMotion.Should().Be(!stored);
    }

    /// <summary>
    /// On the real settings database, a stored choice outlives a restart and still beats the platform.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AStoredChoice_OnSqlite_SurvivesARestart_AndBeatsThePlatform()
    {
        using var database = new SqliteSettings();
        var first = new EffectsSettings(await database.OpenAsync(), new RecordingFxService(), NullLogger<EffectsSettings>.Instance, new FixedPlatformMotion(true));
        await first.LoadAsync();
        first.ReducedMotion.Should().BeTrue("nothing is stored yet, so the platform's setting holds");
        await first.SetReducedMotionAsync(false);

        var restarted = new EffectsSettings(await database.OpenAsync(), new RecordingFxService(), NullLogger<EffectsSettings>.Instance, new FixedPlatformMotion(true));
        await restarted.LoadAsync();

        restarted.ReducedMotion.Should().BeFalse("the player's choice is stored and wins");
    }

    private EffectsSettings CreateSut() => new(_settings, _effects, NullLogger<EffectsSettings>.Instance);

    private sealed class InMemorySettings : ISettingsRepository
    {
        public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

        public Task<string?> GetAsync(string key) => Task.FromResult(Values.TryGetValue(key, out string? value) ? value : null);

        public Task SetAsync(string key, string value)
        {
            Values[key] = value;
            return Task.CompletedTask;
        }
    }

    private sealed class FixedPlatformMotion(bool reduces) : IPlatformMotion
    {
        public bool PrefersReducedMotion() => reduces;
    }
}
