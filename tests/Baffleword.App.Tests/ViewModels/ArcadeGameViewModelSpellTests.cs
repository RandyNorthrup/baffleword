// <copyright file="ArcadeGameViewModelSpellTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using System.Globalization;
using AwesomeAssertions;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Arcade;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Moq;
using Xunit;

/// <summary>
/// What the player sees and hears for a word that does more than score. A spell names what it did, plays its element's
/// sound and flourish (no flourish under reduced motion), and counts toward its achievements; a board goal reached, a
/// constellation and a vault of glyphs each say so on the feedback line.
/// </summary>
public sealed class ArcadeGameViewModelSpellTests
{
    [Theory]
    [InlineData("FIRE", "Fire", SoundEffect.IceMelt, FxPresetIds.CoinSparkle)]
    [InlineData("WATER", "Water", SoundEffect.FloodDrain, FxPresetIds.TimeRipple)]
    [InlineData("DRAIN", "Drain", SoundEffect.FloodDrain, FxPresetIds.TimeRipple)]
    [InlineData("PRUNE", "Nature", SoundEffect.VineCut, FxPresetIds.VineLeaves)]
    [InlineData("CALM", "Calm", SoundEffect.WindGust, FxPresetIds.GustLeaves)]
    [InlineData("FROST", "Clock frozen", SoundEffect.ClockFreezeUsed, FxPresetIds.FrostCrust)]
    [InlineData("BLAST", "Blast", SoundEffect.GemCharge, FxPresetIds.BombBlast)]
    [InlineData("GOLD", "Gold", SoundEffect.GemCharge, FxPresetIds.CoinSparkle)]
    public async Task ASpell_SaysWhatItDid_WithItsElementsSoundAndFlourish(string word, string says, SoundEffect sound, string flourish)
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new FixedOverlayGeometry { ClockRect = new FxRect(300f, 10f, 80f, 40f) };

        TraceWord(host, game, word);

        game.FeedbackText.Should().StartWith(word + " +").And.EndWith(" · " + says);
        game.IsFeedbackGood.Should().BeTrue();
        host.Sounds.Verify(sounds => sounds.Play(sound), Times.AtLeastOnce());
        host.Effects.CommandsOf<PresetPlayedCommand>().Select(command => command.PresetId).Should().Contain(flourish);
    }

    [Fact]
    public async Task UnderReducedMotion_ASpell_IsHeardAndNamed_WithoutItsFlourish()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        host.EffectsSettings.SetupGet(settings => settings.ReducedMotion).Returns(true);
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new FixedOverlayGeometry { ClockRect = new FxRect(300f, 10f, 80f, 40f) };

        TraceWord(host, game, "PRUNE");

        game.FeedbackText.Should().EndWith(" · Nature");
        host.Sounds.Verify(sounds => sounds.Play(SoundEffect.VineCut), Times.Once());
        host.Effects.CommandsOf<PresetPlayedCommand>().Should().BeEmpty();
    }

    [Fact]
    public async Task FourElementsInOneRun_CountOnce()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        using ArcadeGameViewModel game = await host.GameAsync();

        foreach (string word in new[] { "FIRE", "BURN", "RAIN", "CHOP" })
        {
            TraceWord(host, game, word);
        }

        host.Achievements.Verify(service => service.RecordEvent("spells.elementalist-runs", It.IsAny<long>()), Times.Never(), "no word of air yet");
        TraceWord(host, game, "STILL");
        TraceWord(host, game, "CALM");

        host.Achievements.Verify(service => service.RecordEvent("spells.elementalist-runs", 1), Times.Once());
    }

    [Fact]
    public async Task ACalmWord_StopsTheComingGust_AndCountsAsACounter()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("[]", weather: """[{ "event": "wind-gust", "at": 20 }]"""));
        using ArcadeGameViewModel game = await host.GameAsync();

        TraceWord(host, game, "CALM");

        game.FeedbackText.Should().EndWith(" · Gust canceled");
        host.Achievements.Verify(service => service.RecordEvent("spells.counters", 1), Times.Once());
    }

    [Fact]
    public async Task TheGoldenWord_SaysSo_AndPlaysTheGoalsSound()
    {
        var host = new ArcadeTestHost(WithGoal("golden-word"));
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new FixedOverlayGeometry { ClockRect = new FxRect(300f, 10f, 80f, 40f) };
        ArcadeTileViewModel[] run = ArcadeTestHost.FreshRun(game);
        string word = string.Concat(run.Select(tile => tile.Face));
        host.Words.LoadWords([word]);
        game.Session!.Goal!.Refresh(game.Session.Board, host.Solver, new HashSet<string>(), 3);

        ArcadeTestHost.Trace(game, run);

        game.FeedbackText.Should().StartWith(word + " +").And.Contain(" · Golden Word!");
        host.Sounds.Verify(sounds => sounds.Play(SoundEffect.BoardCleared), Times.Once());
        host.Effects.CommandsOf<PresetPlayedCommand>().Select(command => command.PresetId).Should().Contain(FxPresetIds.CoinSparkle);
    }

    [Fact]
    public async Task ThreeStarsInAWord_DrawTheirConstellation()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "star", "chance": 1, "maximum": 3 }]"""));
        using ArcadeGameViewModel game = await host.GameAsync();

        TraceWord(host, game, "TEA", keepTiles: true);

        game.FeedbackText.Should().Contain(" · Constellation!");
        host.Effects.Commands.Should().Contain(command => command.Kind == FxCommandKind.HintTrail, "the stars are joined by a line");
    }

    [Theory]
    [InlineData("glyph", 3, "extra_vault")]
    [InlineData("gold", 1, null)]
    public async Task AWordsReward_ShowsItsIcon(string modifier, int count, string? icon)
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld(string.Create(CultureInfo.InvariantCulture, $$"""[{ "modifier": "{{modifier}}", "chance": 1, "maximum": {{count}} }]""")));
        using ArcadeGameViewModel game = await host.GameAsync();

        TraceWord(host, game, "TEA", keepTiles: true);

        game.FeedbackIcon.Should().Be(icon);
    }

    // The short world with a board goal on both its levels.
    private static ArcadeCatalog WithGoal(string goal) => ArcadeCatalog.Parse(
        ArcadeTestHost.ShortWorldCatalog.Replace("\"board\": \"Standard\", \"seconds\": 60,", $"\"board\": \"Standard\", \"goal\": \"{goal}\", \"seconds\": 60,", StringComparison.Ordinal),
        ModifierCatalog.Default);

    // Spells a word along the board's top row and back through the second, and traces it. The word's tiles are plain
    // unless a test keeps the modifiers the level put on them.
    private static void TraceWord(ArcadeTestHost host, ArcadeGameViewModel game, string word, bool keepTiles = false)
    {
        host.Words.LoadWords([word]);
        ArcadeBoard board = game.Session!.Board;
        int last = board.Columns - 1;
        TilePosition[] path = [.. Enumerable.Range(0, word.Length).Select(i => i <= last ? new TilePosition(0, i) : new TilePosition(1, last - (i - last - 1)))];
        for (int i = 0; i < path.Length; i++)
        {
            ArcadeTile tile = board.TileAt(path[i]) with { Face = word[i].ToString() };
            board.Replace(path[i], keepTiles ? tile : tile with { Modifier = null, ModifierState = default });
        }

        ArcadeTestHost.Trace(game, [.. path.Select(square => ArcadeTestHost.TileAt(game, square.Row, square.Column))]);
    }
}
