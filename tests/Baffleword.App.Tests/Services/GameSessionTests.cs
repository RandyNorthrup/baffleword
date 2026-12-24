// <copyright file="GameSessionTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Repositories;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The game session holds the setup of the next round in memory and remembers the last one chosen as "LastSetup";
/// storage problems never stop a round from starting.
/// </summary>
public sealed class GameSessionTests
{
    private readonly InMemorySettingsRepository _settings = new();

    [Fact]
    public void CurrentSetup_BeforeAnySelection_IsStandardTournament()
    {
        CreateSut().CurrentSetup.Should().Be(GameSetup.Tournament(GameMode.Standard));
    }

    [Fact]
    public async Task SelectAsync_MakesTheSetupCurrent_AndSavesItAsLastSetup()
    {
        GameSession sut = CreateSut();
        GameSetup setup = GameSetup.Tournament(GameMode.SuperBoard);

        await sut.SelectAsync(setup);

        sut.CurrentSetup.Should().Be(setup);
        _settings.Values.Should().ContainKey(GameSession.LastSetupSettingKey)
            .WhoseValue.Should().Be(GameSetupJson.ToJson(setup));
        _settings.Values.Should().NotContainKey("GameMode", "the old GameMode hand-off is gone");
    }

    [Fact]
    public void SelectAsync_ChangesTheCurrentSetupBeforeTheSaveFinishes()
    {
        var pending = new TaskCompletionSource();
        var slow = new Mock<ISettingsRepository>();
        slow.Setup(s => s.SetAsync(It.IsAny<string>(), It.IsAny<string>())).Returns(pending.Task);
        var sut = new GameSession(slow.Object, NullLogger<GameSession>.Instance);
        GameSetup setup = GameSetup.Tournament(GameMode.BigBoard);

        Task selecting = sut.SelectAsync(setup);

        sut.CurrentSetup.Should().Be(setup);
        selecting.IsCompleted.Should().BeFalse();
        pending.SetResult();
    }

    [Fact]
    public async Task SelectAsync_WhenSavingFails_StillSelectsAndDoesNotThrow()
    {
        var failing = new Mock<ISettingsRepository>();
        failing.Setup(s => s.SetAsync(It.IsAny<string>(), It.IsAny<string>())).ThrowsAsync(new IOException("disk full"));
        var sut = new GameSession(failing.Object, NullLogger<GameSession>.Instance);
        GameSetup setup = GameSetup.Tournament(GameMode.BigBoard);

        Func<Task> act = () => sut.SelectAsync(setup);

        await act.Should().NotThrowAsync();
        sut.CurrentSetup.Should().Be(setup);
    }

    [Fact]
    public async Task SelectAsync_WithNull_Throws()
    {
        Func<Task> act = () => CreateSut().SelectAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task LastSetup_IsRestoredInTheNextSession()
    {
        GameSetup seeded = GameSetup.Tournament(GameMode.BigBoard, new BoardSeed(42UL));
        await CreateSut().SelectAsync(seeded);

        // A new process: a fresh session over the same settings store.
        GameSetup? restored = await CreateSut().LoadLastSetupAsync();

        restored.Should().Be(seeded);
    }

    [Fact]
    public async Task LoadLastSetupAsync_WithNothingSaved_IsNull()
    {
        (await CreateSut().LoadLastSetupAsync()).Should().BeNull();
    }

    [Theory]
    [InlineData("BigBoard")]
    [InlineData("{\"version\":99}")]
    [InlineData("{not json")]
    public async Task LoadLastSetupAsync_WithAnUnreadableValue_IsNull(string stored)
    {
        _settings.Values[GameSession.LastSetupSettingKey] = stored;

        (await CreateSut().LoadLastSetupAsync()).Should().BeNull();
    }

    [Fact]
    public async Task LoadLastSetupAsync_WhenReadingFails_IsNullAndDoesNotThrow()
    {
        var failing = new Mock<ISettingsRepository>();
        failing.Setup(s => s.GetAsync(It.IsAny<string>())).ThrowsAsync(new IOException("locked"));
        var sut = new GameSession(failing.Object, NullLogger<GameSession>.Instance);

        (await sut.LoadLastSetupAsync()).Should().BeNull();
    }

    [Fact]
    public void Constructor_WithNullSettings_Throws()
    {
        Action act = () => _ = new GameSession(null!, NullLogger<GameSession>.Instance);

        act.Should().Throw<ArgumentNullException>().WithParameterName("settingsRepository");
    }

    [Fact]
    public async Task TheLastCustomSetup_IsRemembered_ThroughOtherStyles_AndIntoTheNextSession()
    {
        // M3: the Custom setup screen starts from the last Custom rules, even after Tournament or Casual rounds.
        GameSetup custom = GameSetup.Custom(GameMode.SuperBoard, null, 5, hintsEnabled: false);
        GameSession first = CreateSut();
        await first.SelectAsync(custom);
        await first.SelectAsync(GameSetup.Tournament(GameMode.Standard));
        await first.SelectAsync(GameSetup.Casual(GameMode.BigBoard));

        GameSession next = CreateSut();

        (await next.LoadLastSetupAsync(PlayStyle.Custom)).Should().Be(custom);
        (await next.LoadLastSetupAsync(PlayStyle.Casual)).Should().Be(GameSetup.Casual(GameMode.BigBoard));
        (await next.LoadLastSetupAsync()).Should().Be(GameSetup.Casual(GameMode.BigBoard), "the overall last setup is the latest of any style");
        _settings.Values.Should().ContainKey("LastSetup.Custom").WhoseValue.Should().Be(GameSetupJson.ToJson(custom));
    }

    [Fact]
    public async Task LoadLastSetupForAStyle_WithNothingSavedForIt_IsNull()
    {
        GameSession sut = CreateSut();
        await sut.SelectAsync(GameSetup.Tournament(GameMode.BigBoard));

        (await sut.LoadLastSetupAsync(PlayStyle.Custom)).Should().BeNull();
    }

    [Fact]
    public async Task LoadLastSetupForAStyle_FallsBackToTheOverallLastSetup_WhenItIsOfThatStyle()
    {
        // A LastSetup saved before per-style memory existed.
        GameSetup custom = GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(5), 4, hintsEnabled: true);
        _settings.Values[GameSession.LastSetupSettingKey] = GameSetupJson.ToJson(custom);

        (await CreateSut().LoadLastSetupAsync(PlayStyle.Custom)).Should().Be(custom);
        (await CreateSut().LoadLastSetupAsync(PlayStyle.Casual)).Should().BeNull();
    }

    [Fact]
    public async Task LoadLastSetupForAStyle_IgnoresASetupOfAnotherStyleStoredUnderItsKey()
    {
        _settings.Values[GameSession.LastSetupSettingKeyFor(PlayStyle.Custom)] = GameSetupJson.ToJson(GameSetup.Tournament(GameMode.Standard));

        (await CreateSut().LoadLastSetupAsync(PlayStyle.Custom)).Should().BeNull();
    }

    private GameSession CreateSut() => new(_settings, NullLogger<GameSession>.Instance);
}
