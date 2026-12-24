// <copyright file="ArcadeTileViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Engine;
using Xunit;

/// <summary>
/// The tile's state: each of the tiles draws its own skin or badge, its states told apart by
/// pattern (ice by its layers: the more cracks, the fewer layers; vines that grow in as they arrive), a screen reader
/// says what it is, and every sheet a level's tiles may draw is named, so a level can take the packs it needs.
/// The tiles wear their skins under the letter (a bomb's fuse, lava, a burning tile,
/// Ash, a charged lightning tile, the Fire Opal's and the Pearl's faces, whose letters take their own ink), a submerged
/// tile is blocked and says so, and the weather's sheets are named for its pack; in its fuse's last seconds a bomb's sheet
/// plays faster and the tile takes an urgent tint.
/// </summary>
public sealed class ArcadeTileViewModelTests
{
    [Theory]
    [InlineData(3, "ice_crack_1")]
    [InlineData(2, "ice_crack_2")]
    [InlineData(1, "ice_crack_3")]
    public void Ice_ShowsItsLayersByItsCracks(int layers, string skin)
    {
        var tile = new ArcadeTileViewModel(Tile(new FrozenModifier(), layers), new TilePosition(1, 2), 96);

        tile.HazardSkin.Should().Be(skin);
        tile.HazardSkinClip.Should().Be(SpriteClip.Once);
        tile.Badge.Should().BeNull();
        tile.IsBlocked.Should().BeTrue();
        tile.SpokenName.Should().Be(layers == 1 ? "T, frozen, 1 layer, row 2, column 3" : $"T, frozen, {layers} layers, row 2, column 3");
    }

    [Fact]
    public void AThawedLayer_ChangesTheSkinsPattern_AndTheLastFreesTheTile()
    {
        var tile = new ArcadeTileViewModel(Tile(new FrozenModifier(), 2), new TilePosition(0, 0), 96);
        string? before = tile.HazardSkin;

        tile.Update(Tile(new FrozenModifier(), 1), new TilePosition(0, 0));
        string? after = tile.HazardSkin;
        tile.Update(Tile(null, 0), new TilePosition(0, 0));

        after.Should().NotBe(before, "each layer reads by its pattern, not its color");
        tile.HazardSkin.Should().BeNull();
        tile.IsBlocked.Should().BeFalse();
        tile.SpokenName.Should().Be("T, row 1, column 1");
    }

    [Fact]
    public void Vines_GrowInAroundTheLetter_AndHoldTheirLastFrame()
    {
        var tile = new ArcadeTileViewModel(Tile(new VineModifier(), 0), new TilePosition(0, 0), 96);

        (tile.HazardSkin, tile.HazardSkinClip).Should().Be(("vine_overgrow", SpriteClip.Once));
        tile.SpokenName.Should().Contain("overgrown");
    }

    [Theory]
    [InlineData(ClockModifier.ModifierId, "clock_tick_loop", "clock", 0.62)]
    [InlineData(GemModifier.ModifierId, "gem_shatter", "gem", 0.62)]
    [InlineData(CoinModifier.ModifierId, "coin_spin_loop", "coin", 0.8)]
    public void BonusTiles_WearACornerBadge_AndKeepTheirLetterClear(string modifier, string badge, string spoken, double boxShare)
    {
        var tile = new ArcadeTileViewModel(Tile(ModifierCatalog.Default.Get(modifier), 0), new TilePosition(0, 0), 96);

        tile.Badge.Should().Be(badge);
        tile.BadgeBox!.Value.Share.Should().Be(boxShare, "the coin's sheet puts its coin on the corner itself; the others center theirs");
        tile.HazardSkin.Should().BeNull("a bonus tile's letter stays clear");
        tile.Letter.Should().Be("T");
        tile.SpokenName.Should().Be($"T, {spoken}, row 1, column 1");
    }

    [Fact]
    public void AGem_ShowsItsStillGem_UntilAWordShattersIt()
    {
        var tile = new ArcadeTileViewModel(Tile(new GemModifier(), 0), new TilePosition(0, 0), 96);

        tile.BadgeClip.Should().Be(ArcadeTileArt.FirstFrame);
        ArcadeTileArt.Used(GemModifier.ModifierId).Should().Be("gem_shatter");
    }

    [Theory]
    [InlineData(BombModifier.ModifierId, "bomb_fuse_loop", "bomb", false)]
    [InlineData(LavaModifier.ModifierId, "lava_flow_loop", "lava", true)]
    [InlineData(BurningModifier.ModifierId, "dragon_burning_tile_loop", "burning", true)]
    [InlineData(AshModifier.ModifierId, "ash_tile", "ash", true)]
    [InlineData(LightningModifier.ModifierId, "lightning_charged_loop", "lightning", false)]
    [InlineData(FireOpalModifier.ModifierId, "opal_prism_loop", "fire opal", false)]
    [InlineData(PearlModifier.ModifierId, "pearl_skin_loop", "pearl", false)]
    public void IncrementBsTiles_WearTheirSkinsUnderTheLetter(string modifier, string skin, string spoken, bool blocked)
    {
        var tile = new ArcadeTileViewModel(Tile(ModifierCatalog.Default.Get(modifier), 0), new TilePosition(0, 0), 96);

        tile.HazardSkin.Should().Be(skin);
        tile.HazardSkinClip.Should().Be(modifier == AshModifier.ModifierId ? ArcadeTileArt.FirstFrame : SpriteClip.Loop, "a skin loops; Ash is still");
        tile.IsBlocked.Should().Be(blocked);
        tile.IsOpal.Should().Be(modifier == FireOpalModifier.ModifierId, "the Fire Opal's letter takes its own ink");
        tile.IsPearl.Should().Be(modifier == PearlModifier.ModifierId, "the Pearl's letter takes its own ink");
        tile.IsAsh.Should().Be(modifier == AshModifier.ModifierId, "Ash's dark face takes a light letter");
        tile.SpokenName.Should().Be($"T, {spoken}, row 1, column 1");
    }

    [Theory]
    [InlineData(6.95, false, 3, 1)]
    [InlineData(7.0, true, 3, 2)]
    [InlineData(9.95, true, 3, 2)]
    [InlineData(4.95, false, 5, 1)]
    [InlineData(5.0, true, 5, 2)]
    public void ABombsFuse_BurnsFasterInItsLastSeconds_WithAnUrgentTint(double elapsed, bool isShort, int fastSeconds, double rate)
    {
        // The fuse's last part (3 s shipped; 5 s in a tuning that says so) plays its sheet at the tuning's rate (2).
        TileTuning tiles = ArcadeTuning.Shipped.Tiles with { BombFastFuse = TimeSpan.FromSeconds(fastSeconds) };
        var tile = new ArcadeTileViewModel(Tile(new BombModifier(), 0), new TilePosition(0, 0), 96, tiles: tiles);

        tile.Update(Tile(new BombModifier(), 0) with { ModifierState = new ModifierState(0, TimeSpan.FromSeconds(elapsed)) }, new TilePosition(0, 0));

        tile.IsFuseShort.Should().Be(isShort);
        (tile.HazardSkin, tile.HazardSkinClip).Should().Be(("bomb_fuse_loop", SpriteClip.Loop.Faster(rate)));
    }

    [Fact]
    public void TheTricks_ALockedTileWearsItsChainsUntilBroken_AFadingTileShowsQuestionMark_ASpinnerSaysSo()
    {
        var locked = new ArcadeTileViewModel(Tile(new LockedModifier(), 1), new TilePosition(0, 0), 96);
        (string? Skin, string Spoken) chained = (locked.HazardSkin, locked.SpokenName);
        locked.Update(Tile(new LockedModifier(), 0), new TilePosition(0, 0));
        var fading = new ArcadeTileViewModel(Tile(new FadingModifier(), 0), new TilePosition(0, 0), 96);
        string early = fading.Letter;
        fading.Update(Tile(new FadingModifier(), 0) with { ModifierState = new ModifierState(0, TimeSpan.FromSeconds(4)) }, new TilePosition(0, 0));
        var spinner = new ArcadeTileViewModel(Tile(new SpinnerModifier(), 0), new TilePosition(0, 0), 96);

        chained.Should().Be((ArcadeTileArt.ChainSkin, "T, locked, row 1, column 1"));
        (locked.HazardSkin, locked.SpokenName).Should().Be((null, "T, unlocked, row 1, column 1"), "the broken chain leaves a plain-looking tile");
        early.Should().Be("T");
        (fading.IsFaded, fading.Letter, fading.SpokenName).Should().Be((true, "?", "?, faded, row 1, column 1"), "the faded letter isn't read out either");
        (spinner.IsSpinner, spinner.IsBlocked, spinner.SpokenName).Should().Be((true, false, "T, spinner, row 1, column 1"));
        ArcadeTileArt.SheetsFor([LockedModifier.ModifierId]).Should().Equal(ArcadeTileArt.ChainBreak, ArcadeTileArt.ChainSkin);
        ArcadeTileArt.SheetsOf(ConsumableKind.Anchor).Should().Equal(ArcadeTileArt.AnchorHold);
    }

    [Fact]
    public void ASubmergedTile_IsBlocked_AndSaysItIsUnderWater_UntilTheWaterDrains()
    {
        var tile = new ArcadeTileViewModel(Tile(null, 0), new TilePosition(3, 0), 96, isSubmerged: true);
        bool blocked = tile.IsBlocked;
        string spoken = tile.SpokenName;

        tile.Update(Tile(null, 0), new TilePosition(3, 0), isSubmerged: false);

        (blocked, tile.IsSubmerged, tile.IsBlocked).Should().Be((true, false, false));
        spoken.Should().Be("T, under water, row 4, column 1");
    }

    [Fact]
    public void TheSheetsIncrementBsMechanicsDraw_AreNamed_ForTheirPacks()
    {
        ArcadeTileArt.SheetsFor([BombModifier.ModifierId, LavaModifier.ModifierId]).Should().BeEquivalentTo(
            "bomb_fuse_loop", "bomb_defuse", "bomb_explosion", "lava_flow_loop", "dragon_burning_tile_loop", "burn_to_ash", "ash_tile");
        ArcadeTileArt.SheetsFor([LightningModifier.ModifierId, PearlModifier.ModifierId, FireOpalModifier.ModifierId]).Should().BeEquivalentTo(
            "lightning_charged_loop", "lightning_strike", "pearl_skin_loop", "pearl_use", "opal_prism_loop", "opal_use");
        ArcadeTileArt.SheetsFor(WeatherKinds.Ids).Should().BeEquivalentTo(
            "frost_bloom", "lava_bomb_loop", "lightning_strike", "storm_cloud_loop", "wind_streaks_loop", "water_ripple");
        Enum.GetValues<WeatherKind>().Select(ArcadeTileArt.Icon).Should().OnlyHaveUniqueItems("a banner's emblem tells its weather apart");
    }

    [Fact]
    public void TheSheetsALevelsTilesDraw_AreNamed_ForTheirPacks()
    {
        ArcadeTileArt.SheetsFor([FrozenModifier.ModifierId, VineModifier.ModifierId, ClockModifier.ModifierId, GemModifier.ModifierId]).Should().BeEquivalentTo(
            "ice_crack_1", "ice_crack_2", "ice_crack_3", "ice_shatter", "ice_melt", "vine_overgrow", "vine_cut_retract", "clock_tick_loop", "clock_bonus", "gem_shatter");
        ArcadeTileArt.SheetsFor([]).Should().BeEmpty();
    }

    private static ArcadeTile Tile(TileModifier? modifier, int charges) => new()
    {
        Id = 7,
        Die = 13,
        Face = "T",
        Modifier = modifier,
        ModifierState = new ModifierState(charges, TimeSpan.Zero),
    };
}
