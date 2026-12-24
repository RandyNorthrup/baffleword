// <copyright file="SpritePackTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Effects;

using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Effects;
using Baffleword.App.Services;
using Baffleword.App.Tests.ViewModels;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Engine;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The shipped sprite packs in play: every level's art fits the memory the library may take, and a screen that changes
/// its mind while a pack decodes ends up holding only what it asked for last.
/// </summary>
public sealed class SpritePackTests
{
    private static readonly Lazy<Dictionary<string, SpriteSheetManifest>> _sheets = new(() =>
        Directory.EnumerateDirectories(ArcadeSprites.ShippedFolder())
            .Select(folder => Path.Combine(folder, Path.GetFileName(folder) + ".json"))
            .Where(File.Exists)
            .Select(path => SpriteSheetManifest.Parse(File.ReadAllText(path)))
            .ToDictionary(manifest => manifest.Name!, StringComparer.Ordinal));

    public static TheoryData<string> Worlds => [.. ArcadeCatalog.Default.Worlds.Where(world => world.Levels.Count > 0).Select(world => world.Id)];

    [Theory]
    [MemberData(nameof(Worlds))]
    public void EveryLevel_WithItsVisitorAndCompanion_FitsTheSpriteBudget(string worldId)
    {
        foreach (ArcadeLevelDefinition level in ArcadeCatalog.Default.GetWorld(worldId).Levels)
        {
            IReadOnlyList<string> mechanics = ArcadeGameViewModel.MechanicsOf(level);
            IEnumerable<string> art =
            [
                .. ArcadeTileArt.SheetsFor(mechanics),
                .. ArcadeCatalog.Default.Economy.Consumables.SelectMany(item => ArcadeTileArt.SheetsOf(item.Kind)),
                .. mechanics.Select(BossArt.For).SelectMany(boss => boss?.Sheets ?? []),
                .. SheetsOf(level.Visitor),
                .. level.SlothAssist ? SheetsOf("sloth") : [],
                ArcadeGameViewModel.ReviveSheet,
            ];

            BytesWith(art).Should().BeLessThanOrEqualTo(SpriteLibrary.DefaultBudgetBytes, "level {0} of {1} draws all of it at once", level.Number, worldId);
        }
    }

    [Fact]
    public async Task ASlot_ThatChangesItsMindWhileAPackDecodes_HoldsOnlyTheLastOne()
    {
        using SpriteLibrary library = ArcadeSprites.Load(NullLogger.Instance);
        long always = library.DecodedBytes;
        using var slot = new SpritePackSlot(library);

        Task first = slot.TakeAsync(SheetsOf("spider"));
        Task second = slot.TakeAsync(SheetsOf("mole"));
        Task<IReadOnlyList<string>> last = slot.TakeAsync(SheetsOf("owl"));
        await Task.WhenAll(first, second, last);

        (await last).Should().BeEmpty();
        slot.Packs.Should().Equal("visitor-owl");
        library.TryGet(VisitorArt.For(RoamingCreature.Find("spider")!).Sheets("spider")[0], out _).Should().BeFalse("the spider's art went back as it came");
        slot.Clear();
        library.DecodedBytes.Should().Be(always);
    }

    /// <summary>
    /// A screen can close while its art decodes, and ask for more as it goes: nothing may stay in memory after it.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ASlotThatCloses_KeepsNothing()
    {
        using SpriteLibrary library = ArcadeSprites.Load(NullLogger.Instance);
        long always = library.DecodedBytes;
        var slot = new SpritePackSlot(library);

        Task<IReadOnlyList<string>> decoding = slot.TakeAsync(SheetsOf("spider"));
        slot.Dispose();
        IReadOnlyList<string> late = await slot.TakeAsync(SheetsOf("mole"));

        (await decoding).Should().BeEmpty();
        late.Should().BeEmpty();
        slot.Packs.Should().BeEmpty();
        library.DecodedBytes.Should().Be(always);
    }

    /// <summary>
    /// Boss Rush brings one boss after another, and two of them never fit in memory together: the second must still show.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task TheSecondBossOfARush_HasItsArt()
    {
        ArcadeCatalog catalog = ArcadeCatalog.Default;
        ArcadeWorld[] scenes = [catalog.Worlds.Single(world => world.Levels.Any(level => level.Boss?.Id == "steampunk-robot")), catalog.Worlds.Single(world => world.Levels.Any(level => level.Boss?.Id == "sphinx"))];
        ArcadeWorld course = scenes[0] with
        {
            Id = "boss-rush",
            Levels = [.. scenes.Select((world, i) => world.Levels[^1] with { Number = i + 1, Boss = world.Levels[^1].Boss! with { Hp = 1 } })],
        };
        var host = new ArcadeTestHost(catalog, ArcadeLaunchRequest.ForChallenge(new ArcadeChallenge(ArcadeMode.BossRush, course, scenes, ArcadeTestHost.Seed)))
        {
            Sprites = ArcadeSprites.Load(NullLogger.Instance),
        };
        using SpriteLibrary library = host.Sprites;
        using ArcadeGameViewModel game = await host.GameAsync();
        library.TryGet(BossArt.For("steampunk-robot")!.Idle, out _).Should().BeTrue("the first boss is on its stage");

        ArcadeTileViewModel[] row = [
            .. Enumerable.Range(0, game.Rows)
                .Select(index => game.Tiles.Where(tile => tile.Row == index).OrderBy(tile => tile.Column).ToArray())
                .First(tiles => tiles.All(tile => !tile.IsWildcard && !tile.IsBlocked))
        ];
        host.Words.LoadWords([string.Concat(row.Select(tile => tile.Face))]);
        ArcadeTestHost.Trace(game, row);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(6));
        game.Phase.Should().Be(ArcadePhase.LevelComplete);
        game.ContinueCommand.Execute(null);
        for (int wait = 0; wait < 1000 && game.Phase != ArcadePhase.Playing; wait++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        game.Phase.Should().Be(ArcadePhase.Playing);
        BossArt.For("sphinx")!.Sheets.Should().BeSubsetOf(library.LoadedNames(), "the second boss is on its stage");
        library.TryGet(BossArt.For("steampunk-robot")!.Idle, out _).Should().BeFalse("the first gave its memory back");
    }

    [Theory]
    [InlineData(0, 10, 0.5, 5)]
    [InlineData(40, 20, 0.25, 35)]
    [InlineData(0, 400, 0.5, 400)]
    [InlineData(double.NaN, 30, 0.5, 30)]
    public void ACreaturesStep_Glides_AndAJumpToANewPlace_LandsAtOnce(double from, double to, double progress, double expected) =>
        GlideTransition.At(progress, from, to).Should().BeApproximately(expected, 1e-9);

    private static IReadOnlyList<string> SheetsOf(string? creature) =>
        creature is not null && RoamingCreature.Find(creature) is { } visitor ? VisitorArt.For(visitor).Sheets(visitor.Id) : [];

    // The sheets always loaded, and every sheet of each pack some art draws from.
    private static long BytesWith(IEnumerable<string> art)
    {
        HashSet<string> packs = [.. art.Where(_sheets.Value.ContainsKey).Select(name => _sheets.Value[name].Pack).OfType<string>()];
        return _sheets.Value.Values.Where(manifest => manifest.Pack is null || packs.Contains(manifest.Pack)).Sum(manifest => manifest.DecodedBytes);
    }
}
