// <copyright file="DisplaySettingsTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.Core.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The display mode, the windowed bounds and the UI size are kept in the settings table,
/// fullscreen on first run, toggled by F11's path, and unreadable values fall back to the defaults.
/// </summary>
public sealed class DisplaySettingsTests : IDisposable
{
    private readonly SqliteSettings _sqlite = new();

    [Fact]
    public async Task FirstRun_IsFullscreen_AtTheAutoUiSize_WithNoWindowedBounds()
    {
        var sut = Create(new InMemorySettingsRepository());

        await sut.LoadAsync();

        sut.Mode.Should().Be(DisplayMode.Fullscreen);
        sut.WindowedMode.Should().Be(DisplayMode.Windowed);
        sut.UiSize.Should().Be(UiSize.Auto);
        sut.WindowedBounds.Should().BeNull();
    }

    [Fact]
    public async Task TheModeTheBoundsAndTheUiSize_SurviveARestart_OnTheRealSettingsTable()
    {
        var first = Create(await _sqlite.OpenAsync());
        await first.LoadAsync();
        await first.SetModeAsync(DisplayMode.Windowed);
        await first.SaveWindowedBoundsAsync(new WindowBounds(-1200, 40, 1024.5, 700));
        await first.SetUiSizeAsync(UiSize.Percent125);

        // A new start: a new repository on the same database file.
        var next = Create(await _sqlite.OpenAsync());
        await next.LoadAsync();

        next.Mode.Should().Be(DisplayMode.Windowed);
        next.WindowedBounds.Should().Be(new WindowBounds(-1200, 40, 1024.5, 700));
        next.UiSize.Should().Be(UiSize.Percent125);
    }

    [Fact]
    public async Task Maximised_IsRestored_AndIsWhatFullscreenTogglesBackTo()
    {
        var store = new InMemorySettingsRepository();
        var first = Create(store);
        await first.LoadAsync();
        await first.SetModeAsync(DisplayMode.Maximised);

        var next = Create(store);
        await next.LoadAsync();
        await next.ToggleFullscreenAsync();
        next.Mode.Should().Be(DisplayMode.Fullscreen);
        await next.ToggleFullscreenAsync();

        next.Mode.Should().Be(DisplayMode.Maximised);
        store.Values[DisplaySettings.ModeKey].Should().Be("Maximised");
    }

    // Grok round 1, finding 3: Maximized, then F11, then a restart: F11 comes back to Maximized.
    [Fact]
    public async Task TheLastModeBeforeFullscreen_SurvivesARestart_OnTheRealSettingsTable()
    {
        var first = Create(await _sqlite.OpenAsync());
        await first.LoadAsync();
        await first.SetModeAsync(DisplayMode.Maximised);
        await first.ToggleFullscreenAsync();
        first.Mode.Should().Be(DisplayMode.Fullscreen);

        var next = Create(await _sqlite.OpenAsync());
        await next.LoadAsync();
        next.WindowedMode.Should().Be(DisplayMode.Maximised, "the mode before fullscreen is kept on its own");
        await next.ToggleFullscreenAsync();

        next.Mode.Should().Be(DisplayMode.Maximised);
    }

    // Grok round 2 (hardening): a stored row holding only Display.Mode = Maximized keeps Maximized after F11 and a restart.
    [Fact]
    public async Task AStoredMaximisedModeAlone_SurvivesF11AndARestart_OnTheRealSettingsTable()
    {
        Baffleword.Data.Repositories.SettingsRepository store = await _sqlite.OpenAsync();
        await store.SetAsync(DisplaySettings.ModeKey, "Maximised");
        var first = Create(store);
        await first.LoadAsync();
        await first.ToggleFullscreenAsync();

        var next = Create(await _sqlite.OpenAsync());
        await next.LoadAsync();
        await next.ToggleFullscreenAsync();

        next.Mode.Should().Be(DisplayMode.Maximised, "the mode before fullscreen is stored with every mode, fullscreen included");
    }

    [Fact]
    public async Task ToggleFullscreen_FromFirstRun_GoesToWindowed_AndBack()
    {
        var store = new InMemorySettingsRepository();
        var sut = Create(store);
        await sut.LoadAsync();
        int changes = 0;
        sut.Changed += (_, _) => changes++;

        await sut.ToggleFullscreenAsync();
        sut.Mode.Should().Be(DisplayMode.Windowed);
        await sut.ToggleFullscreenAsync();

        sut.Mode.Should().Be(DisplayMode.Fullscreen);
        changes.Should().Be(2, "the window follows each change");
        store.Values[DisplaySettings.ModeKey].Should().Be("Fullscreen");
    }

    [Theory]
    [InlineData("Borderless", "7,8", "Huge")]
    [InlineData("2", "1,2,3", "-1")]
    [InlineData("", "a,b,c,d", "Percent200")]
    [InlineData("Windowed ", "10,10,0,600", " percent125")]
    public async Task UnreadableValues_FallBackToTheDefaults_OneByOne(string mode, string window, string size)
    {
        var store = new InMemorySettingsRepository();
        store.Values[DisplaySettings.ModeKey] = mode;
        store.Values[DisplaySettings.WindowKey] = window;
        store.Values[DisplaySettings.UiSizeKey] = size;
        var sut = Create(store);

        await sut.LoadAsync();

        sut.Mode.Should().Be(mode.Trim() == "Windowed" ? DisplayMode.Windowed : DisplayMode.Fullscreen);
        sut.WindowedBounds.Should().BeNull();
        sut.UiSize.Should().Be(size.Trim() == "percent125" ? UiSize.Percent125 : UiSize.Auto);
    }

    [Fact]
    public async Task AStoreThatFails_LoadsTheDefaults_WithoutThrowing()
    {
        var store = new Mock<ISettingsRepository>();
        store.Setup(s => s.GetAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("disk"));
        var sut = Create(store.Object);

        await sut.LoadAsync();

        sut.Mode.Should().Be(DisplayMode.Fullscreen);
        sut.UiSize.Should().Be(UiSize.Auto);
    }

    [Fact]
    public async Task UndefinedValues_AreRefused()
    {
        var sut = Create(new InMemorySettingsRepository());

        Func<Task> mode = () => sut.SetModeAsync((DisplayMode)9);
        Func<Task> size = () => sut.SetUiSizeAsync((UiSize)9);

        await mode.Should().ThrowAsync<ArgumentOutOfRangeException>();
        await size.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    public void Dispose() => _sqlite.Dispose();

    private static DisplaySettings Create(ISettingsRepository store) => new(store, NullLogger<DisplaySettings>.Instance);
}
