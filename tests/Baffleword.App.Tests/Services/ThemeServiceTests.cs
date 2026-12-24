// <copyright file="ThemeServiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.Core.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The stored Theme setting is applied at start-up, and a change is applied immediately
/// and saved.
/// </summary>
public sealed class ThemeServiceTests
{
    private readonly InMemorySettings _settings = new();
    private readonly FakeThemeVariantTarget _target = new();

    public static TheoryData<ThemePreference, string> Preferences => new()
    {
        { ThemePreference.System, "Default" },
        { ThemePreference.Light, "Light" },
        { ThemePreference.Dark, "Dark" },
    };

    [Fact]
    public void Constructor_ThrowsOnNullDependencies()
    {
        var settings = new Mock<ISettingsRepository>().Object;
        ((Action)(() => _ = new ThemeService(null!, _target, NullLogger<ThemeService>.Instance))).Should().Throw<ArgumentNullException>().WithParameterName("settingsRepository");
        ((Action)(() => _ = new ThemeService(settings, null!, NullLogger<ThemeService>.Instance))).Should().Throw<ArgumentNullException>().WithParameterName("target");
        ((Action)(() => _ = new ThemeService(settings, _target, null!))).Should().Throw<ArgumentNullException>().WithParameterName("logger");
    }

    [Theory]
    [MemberData(nameof(Preferences))]
    public async Task LoadAsync_StoredPreference_AppliesTheMatchingThemeVariant(ThemePreference stored, string expectedVariant)
    {
        _settings.Values[ThemeService.SettingKey] = stored.ToString();
        ThemeService sut = CreateSut();

        await sut.LoadAsync();

        sut.CurrentPreference.Should().Be(stored);
        _target.RequestedThemeVariant.Should().NotBeNull();
        _target.RequestedThemeVariant!.Key.Should().Be(expectedVariant);
    }

    [Fact]
    public async Task LoadAsync_ValueIsCaseInsensitive()
    {
        _settings.Values[ThemeService.SettingKey] = " dark ";
        ThemeService sut = CreateSut();

        await sut.LoadAsync();

        sut.CurrentPreference.Should().Be(ThemePreference.Dark);
        _target.RequestedThemeVariant.Should().Be(ThemeVariant.Dark);
    }

    [Fact]
    public async Task LoadAsync_NothingStored_FollowsTheSystem()
    {
        _target.RequestedThemeVariant = ThemeVariant.Light;
        ThemeService sut = CreateSut();

        await sut.LoadAsync();

        sut.CurrentPreference.Should().Be(ThemePreference.System);
        _target.RequestedThemeVariant.Should().Be(ThemeVariant.Default);
    }

    [Theory]
    [InlineData("Purple")]
    [InlineData("2")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task LoadAsync_UnknownValue_FallsBackToSystem(string stored)
    {
        _settings.Values[ThemeService.SettingKey] = stored;
        ThemeService sut = CreateSut();

        await sut.LoadAsync();

        sut.CurrentPreference.Should().Be(ThemePreference.System);
        _target.RequestedThemeVariant.Should().Be(ThemeVariant.Default);
    }

    [Fact]
    public async Task LoadAsync_RepositoryFails_FallsBackToSystemWithoutThrowing()
    {
        var failing = new Mock<ISettingsRepository>();
        failing.Setup(r => r.GetAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("database locked"));
        var sut = new ThemeService(failing.Object, _target, NullLogger<ThemeService>.Instance);

        Func<Task> act = sut.LoadAsync;

        await act.Should().NotThrowAsync();
        sut.CurrentPreference.Should().Be(ThemePreference.System);
        _target.RequestedThemeVariant.Should().Be(ThemeVariant.Default);
    }

    [Theory]
    [MemberData(nameof(Preferences))]
    public async Task SetPreferenceAsync_AppliesAndPersistsUnderTheThemeKey(ThemePreference preference, string expectedVariant)
    {
        ThemeService sut = CreateSut();

        await sut.SetPreferenceAsync(preference);

        sut.CurrentPreference.Should().Be(preference);
        _target.RequestedThemeVariant!.Key.Should().Be(expectedVariant);
        _settings.Values.Should().ContainKey("Theme").WhoseValue.Should().Be(preference.ToString());
    }

    [Fact]
    public async Task SetPreferenceAsync_AppliesImmediately_BeforeTheSaveCompletes()
    {
        var pendingSave = new TaskCompletionSource();
        var slow = new Mock<ISettingsRepository>();
        slow.Setup(r => r.SetAsync(ThemeService.SettingKey, "Dark")).Returns(pendingSave.Task);
        var sut = new ThemeService(slow.Object, _target, NullLogger<ThemeService>.Instance);

        Task save = sut.SetPreferenceAsync(ThemePreference.Dark);

        save.IsCompleted.Should().BeFalse("the save is still in flight");
        _target.RequestedThemeVariant.Should().Be(ThemeVariant.Dark, "the theme must change before the save completes");
        sut.CurrentPreference.Should().Be(ThemePreference.Dark);

        pendingSave.SetResult();
        await save;
        slow.Verify(r => r.SetAsync("Theme", "Dark"), Times.Once);
    }

    [Fact]
    public async Task SetPreferenceAsync_UndefinedValue_ThrowsWithoutApplying()
    {
        _target.RequestedThemeVariant = ThemeVariant.Light;
        ThemeService sut = CreateSut();

        Func<Task> act = () => sut.SetPreferenceAsync((ThemePreference)42);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
        _target.RequestedThemeVariant.Should().Be(ThemeVariant.Light);
        _settings.Values.Should().NotContainKey(ThemeService.SettingKey);
    }

    [Fact]
    public async Task ChosenPreference_IsRestoredOnTheNextStartup()
    {
        await CreateSut().SetPreferenceAsync(ThemePreference.Dark);

        // A new process: a fresh service and application, the same settings store.
        var nextTarget = new FakeThemeVariantTarget();
        var nextStart = new ThemeService(_settings, nextTarget, NullLogger<ThemeService>.Instance);
        await nextStart.LoadAsync();

        nextStart.CurrentPreference.Should().Be(ThemePreference.Dark);
        nextTarget.RequestedThemeVariant.Should().Be(ThemeVariant.Dark);
    }

    [Theory]
    [InlineData(ThemePreference.System, "Default")]
    [InlineData(ThemePreference.Light, "Light")]
    [InlineData(ThemePreference.Dark, "Dark")]
    public void ToThemeVariant_MapsEachPreference(ThemePreference preference, string expected)
    {
        ThemeService.ToThemeVariant(preference).Key.Should().Be(expected);
    }

    private ThemeService CreateSut() => new(_settings, _target, NullLogger<ThemeService>.Instance);

    private sealed class FakeThemeVariantTarget : IThemeVariantTarget
    {
        public ThemeVariant? RequestedThemeVariant { get; set; }
    }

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
}
