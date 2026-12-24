// <copyright file="ArcadeTileArt.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Baffleword.Core.Arcade;
using Baffleword.Fx.Engine;

/// <summary>
/// Which sheets draw each Arcade tile and weather event, in one table: the skin over its face and under its letter (ice by
/// its layers, the vines' wreath, a bomb's fuse, lava, a burning tile, Ash, a charged lightning tile, the Fire Opal's and
/// the Pearl's faces), the badge in its corner (a Clock, a Gem, a Coin), the one-shots it plays when a word uses it,
/// when it is cleared, when it bursts with a word and when a consumable clears it, and each weather event's one-shots,
/// sheets and icon. Gold's and the wildcard's skins under the letter stay in the game view. A tile whose
/// art hasn't landed simply has no entry, so it plays as a plain tile with its rules.
/// </summary>
public static class ArcadeTileArt
{
    /// <summary>The Mole King's hole, the skin of a tile whose letter he stole (its letter hidden).</summary>
    public const string MoleHole = "mole_hole_tile";

    /// <summary>The Locked tile's chains, crossed over its face under its letter, a light rim round them.</summary>
    public const string ChainSkin = "chain_lock_loop";

    /// <summary>The chains snapping as a word breaks them; the tile stays.</summary>
    public const string ChainBreak = "chain_break";

    /// <summary>
    /// The Anchor's chain border, a still (the hold loop's first frame), which <see cref="AnchorChainLayout"/> lays along
    /// the board tray's border.
    /// </summary>
    public const string AnchorHold = "anchor_chain_hold_loop";

    /// <summary>The Torch's wall of flame, swept across the board.</summary>
    public const string TorchWall = "torch_flame_wall";

    /// <summary>The Shears' snip, swept across the board.</summary>
    public const string ShearsSnip = "shears_snip";

    /// <summary>The Hammer striking its tile.</summary>
    public const string HammerSmash = "hammer_smash";

    /// <summary>
    /// The box the Clock's and the Gem's badges are drawn in: 62% of the tile at its top-right corner, hanging 22% of
    /// its size past the corner, up and right, so the badge stays clear of the widest letters (W, M, Qu). Their sheets
    /// center their subject on the tile.
    /// </summary>
    public static readonly BadgeBox SubjectBadge = new(0.62, 0.22);

    /// <summary>
    /// The box the coin's badge is drawn in: its sheet already places the coin on the tile's top-right corner (its
    /// <c>tile_rect</c>), so the box is 80% of the tile at that corner, which keeps the coin clear of the widest letters.
    /// </summary>
    public static readonly BadgeBox CornerBadge = new(0.8, 0);

    /// <summary>The ice skin by layers left: the more cracks, the fewer layers (3, 2 and 1).</summary>
    private static readonly string[] _iceStages = ["ice_crack_3", "ice_crack_2", "ice_crack_1"];

    /// <summary>Gets a still first frame: a one-shot shown as its subject before it plays (a Gem before it shatters).</summary>
    public static SpriteClip FirstFrame { get; } = SpriteClip.Range(0, 0);

    /// <summary>
    /// Gets the hazard skin a tile shows over its face and under its letter, and how it plays: a bomb's fuse loops at
    /// <see cref="TileTuning.BombFastRate"/> times its speed in its last seconds (<see cref="BombModifier.IsFuseShort"/>).
    /// </summary>
    /// <param name="tile">The tile.</param>
    /// <param name="tiles">The tiles' tuning; the shipped tuning's when <see langword="null"/>.</param>
    /// <returns>The sheet and clip, or <see langword="null"/> for none.</returns>
    public static (string Sheet, SpriteClip Clip)? HazardSkin(ArcadeTile tile, TileTuning? tiles = null)
    {
        ArgumentNullException.ThrowIfNull(tile);
        TileTuning tuning = tiles ?? ArcadeTuning.Shipped.Tiles;
        return tile.Modifier?.Id switch
        {
            "retro-tv" => (tile.Id % 2 == 0 ? "tv_casing_plastic" : "tv_casing_wood", tile.ModifierState.ChannelHold > TimeSpan.Zero ? SpriteClip.Range(1, 1) : SpriteClip.Range(0, 0)),
            FrozenModifier.ModifierId => (_iceStages[Math.Clamp(tile.ModifierState.Charges, 1, _iceStages.Length) - 1], SpriteClip.Once),
            VineModifier.ModifierId => ("vine_overgrow", SpriteClip.Once),
            BombModifier.ModifierId => ("bomb_fuse_loop", BombModifier.IsFuseShort(tile.ModifierState, tuning) ? SpriteClip.Loop.Faster(tuning.BombFastRate) : SpriteClip.Loop),
            LavaModifier.ModifierId => ("lava_flow_loop", SpriteClip.Loop),
            BurningModifier.ModifierId => ("dragon_burning_tile_loop", SpriteClip.Loop),
            FlamingModifier.ModifierId => ("dragon_burning_tile_loop", SpriteClip.Loop),
            HoleModifier.ModifierId => (MoleHole, FirstFrame),
            AshModifier.ModifierId => ("ash_tile", FirstFrame),
            LightningModifier.ModifierId => ("lightning_charged_loop", SpriteClip.Loop),
            FireOpalModifier.ModifierId => ("opal_prism_loop", SpriteClip.Loop),
            PearlModifier.ModifierId => ("pearl_skin_loop", SpriteClip.Loop),
            LockedModifier.ModifierId when LockedModifier.IsChained(tile.ModifierState) => (ChainSkin, SpriteClip.Loop),
            _ => null,
        };
    }

    /// <summary>
    /// Gets the sheets a consumable draws as it is used (the Anchor's chain border as it drops and holds, the Torch's
    /// flame wall, the Shears' snip, the Hammer's smash): what a loadout holding it needs loaded.
    /// </summary>
    /// <param name="kind">The consumable's effect.</param>
    /// <returns>The sheets; none for a consumable that draws from the board's own.</returns>
    public static IReadOnlyList<string> SheetsOf(ConsumableKind kind) => kind switch
    {
        ConsumableKind.Anchor => [AnchorHold],
        ConsumableKind.MeltIce => [TorchWall],
        ConsumableKind.CutVines => [ShearsSnip],
        ConsumableKind.Hammer => [HammerSmash],
        _ => [],
    };

    /// <summary>
    /// Gets the sheet a consumable sweeps across the board as it is used (the Torch's flame wall, the Shears' snip).
    /// </summary>
    /// <param name="kind">The consumable's effect.</param>
    /// <returns>The sheet, or <see langword="null"/>.</returns>
    public static string? Sweep(ConsumableKind kind) => kind switch
    {
        ConsumableKind.MeltIce => TorchWall,
        ConsumableKind.CutVines => ShearsSnip,
        _ => null,
    };

    /// <summary>
    /// Gets the badge a tile shows at its corner, how it plays, and the box it is drawn in.
    /// </summary>
    /// <param name="tile">The tile.</param>
    /// <returns>The sheet, clip and box, or <see langword="null"/> for none.</returns>
    public static (string Sheet, SpriteClip Clip, BadgeBox Box)? Badge(ArcadeTile tile)
    {
        ArgumentNullException.ThrowIfNull(tile);
        return BadgeOf(tile.Modifier?.Id);
    }

    /// <summary>
    /// Gets the badge a kind of tile shows at its corner, how it plays, and the box it is drawn in.
    /// </summary>
    /// <param name="modifierId">The tile's modifier.</param>
    /// <returns>The sheet, clip and box, or <see langword="null"/> for none.</returns>
    public static (string Sheet, SpriteClip Clip, BadgeBox Box)? BadgeOf(string? modifierId) => modifierId switch
    {
        ClockModifier.ModifierId => ("clock_tick_loop", SpriteClip.Loop, SubjectBadge),
        GemModifier.ModifierId => ("gem_shatter", FirstFrame, SubjectBadge),
        CoinModifier.ModifierId => (FxSpriteNames.CoinSpin, SpriteClip.Loop, CornerBadge),
        _ => null,
    };

    /// <summary>
    /// Gets the one-shot a tile plays above the board when a word uses it.
    /// </summary>
    /// <param name="modifierId">The tile's modifier.</param>
    /// <returns>The sheet, or <see langword="null"/>.</returns>
    public static string? Used(string? modifierId) => modifierId switch
    {
        GoldModifier.ModifierId => FxSpriteNames.GoldBurst,
        WildcardModifier.ModifierId => FxSpriteNames.WildcardReveal,
        ClockModifier.ModifierId => "clock_bonus",
        GemModifier.ModifierId => "gem_shatter",
        BombModifier.ModifierId => "bomb_defuse",
        LightningModifier.ModifierId => "lightning_strike",
        FireOpalModifier.ModifierId => "opal_use",
        PearlModifier.ModifierId => "pearl_use",
        _ => null,
    };

    /// <summary>
    /// Gets the one-shot a tile plays when its modifier is cleared by a word beside it or by time (the last ice layer
    /// shatters, a vine is cut, a bomb explodes, a burning tile turns to Ash).
    /// </summary>
    /// <param name="modifierId">The modifier cleared.</param>
    /// <returns>The sheet, or <see langword="null"/>.</returns>
    public static string? Cleared(string? modifierId) => modifierId switch
    {
        FrozenModifier.ModifierId => "ice_shatter",
        VineModifier.ModifierId => "vine_cut_retract",
        BombModifier.ModifierId => "bomb_explosion",
        BurningModifier.ModifierId => "burn_to_ash",
        FlamingModifier.ModifierId => "burn_to_ash",
        HoleModifier.ModifierId => "mole_letter_return",
        _ => null,
    };

    /// <summary>
    /// Gets the one-shot a tile plays as a boss's attack puts a modifier on it (the Mole King popping up to steal its
    /// letter).
    /// </summary>
    /// <param name="modifierId">The modifier placed.</param>
    /// <returns>The sheet, or <see langword="null"/>.</returns>
    public static string? Placed(string? modifierId) => modifierId switch
    {
        HoleModifier.ModifierId => "mole_pop_up_steal",
        _ => null,
    };

    /// <summary>
    /// Gets the particles a tile throws as a word beside it or a consumable clears its modifier (a cut vine's leaves).
    /// </summary>
    /// <param name="modifierId">The modifier cleared.</param>
    /// <returns>The preset's id, or <see langword="null"/>.</returns>
    public static string? Scattered(string? modifierId) => modifierId switch
    {
        VineModifier.ModifierId => FxPresetIds.VineLeaves,
        _ => null,
    };

    /// <summary>
    /// Gets the one-shot a tile plays as a tile's play bursts it with the word (a lightning chain strikes every tile it
    /// reaches).
    /// </summary>
    /// <param name="modifierId">The modifier that burst it.</param>
    /// <returns>The sheet, or <see langword="null"/>.</returns>
    public static string? Burst(string? modifierId) => modifierId switch
    {
        LightningModifier.ModifierId => "lightning_strike",
        _ => null,
    };

    /// <summary>
    /// Gets the one-shot a tile plays where a weather event lands a tile (a Blizzard's frost, an Eruption's lava bomb, a
    /// Thunderstorm's strike).
    /// </summary>
    /// <param name="kind">The event.</param>
    /// <returns>The sheet, or <see langword="null"/>.</returns>
    public static string? Landed(WeatherKind kind) => kind switch
    {
        WeatherKind.Blizzard => "frost_bloom",
        WeatherKind.Eruption => "lava_bomb_loop",
        WeatherKind.Thunderstorm => "lightning_strike",
        _ => null,
    };

    /// <summary>
    /// Gets the sheet a weather event draws as a band over the board while it plays (a Thunderstorm's clouds, a Wind
    /// Gust's streaks across its line).
    /// </summary>
    /// <param name="kind">The event.</param>
    /// <returns>The sheet, or <see langword="null"/>.</returns>
    public static string? Band(WeatherKind kind) => kind switch
    {
        WeatherKind.Thunderstorm => "storm_cloud_loop",
        WeatherKind.WindGust => "wind_streaks_loop",
        _ => null,
    };

    /// <summary>
    /// Gets the icon of a weather event's banner (the Arcade icons' <c>weather_</c> set, and five of the <c>extra_</c>
    /// set's): one of its own for every event, never a tile's.
    /// </summary>
    /// <param name="kind">The event.</param>
    /// <returns>The icon's name.</returns>
    public static string Icon(WeatherKind kind) => kind switch
    {
        WeatherKind.Earthquake => "extra_earthquake",
        WeatherKind.Tornado => "extra_tornado",
        WeatherKind.Heatwave => "extra_heatwave",
        WeatherKind.Aurora => "extra_aurora",
        WeatherKind.Rainbow => "extra_rainbow",
        _ => "weather_" + WeatherKinds.IdOf(kind).Replace('-', '_'),
    };

    /// <summary>
    /// Gets the ambient particles a weather event lays over the board while it plays.
    /// </summary>
    /// <param name="kind">The event.</param>
    /// <returns>The ambient preset's id, or <see langword="null"/> for none (a Wind Gust's streaks are its band).</returns>
    public static string? Particles(WeatherKind kind) => kind switch
    {
        WeatherKind.Earthquake or WeatherKind.Tornado or WeatherKind.Heatwave or WeatherKind.Aurora or WeatherKind.Rainbow => "weather." + WeatherKinds.IdOf(kind),
        WeatherKind.Fireworks or WeatherKind.Sandstorm => WeatherPresets.GoldenHourId,
        WeatherKind.Monsoon or WeatherKind.Riptide => WeatherPresets.FloodId,
        WeatherKind.MeteorShower => WeatherPresets.EruptionId,
        WeatherKind.GoldenHour => WeatherPresets.GoldenHourId,
        WeatherKind.Blizzard => WeatherPresets.BlizzardId,
        WeatherKind.Eruption => WeatherPresets.EruptionId,
        WeatherKind.Thunderstorm => WeatherPresets.ThunderstormId,
        WeatherKind.Flood => WeatherPresets.FloodId,
        _ => null,
    };

    /// <summary>
    /// Gets the one-shot each tile a consumable clears plays (Torch's melt, Shears' cut, Defuse's snuffed fuse).
    /// </summary>
    /// <param name="kind">The consumable's effect.</param>
    /// <returns>The sheet, or <see langword="null"/>.</returns>
    public static string? ClearedBy(ConsumableKind kind) => kind switch
    {
        ConsumableKind.MeltIce => "ice_melt",
        ConsumableKind.CutVines => "vine_cut_retract",
        ConsumableKind.DefuseBombs => "bomb_defuse",
        _ => null,
    };

    /// <summary>
    /// Gets every sheet the given mechanics may draw: what a level that can bring them needs loaded. A mechanic is a
    /// tile's modifier or a weather event's id (<see cref="ArcadeMechanics"/>).
    /// </summary>
    /// <param name="modifierIds">The mechanics' ids.</param>
    /// <returns>The sheets, each once.</returns>
    public static IReadOnlyList<string> SheetsFor(IEnumerable<string> modifierIds)
    {
        ArgumentNullException.ThrowIfNull(modifierIds);
        var sheets = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string id in modifierIds)
        {
            if (id == "retro-tv")
            {
                sheets.UnionWith(["tv_casing_plastic", "tv_casing_wood", "antenna_wiggle_loop"]);
            }

            if (id is "golden-word" or "light-board")
            {
                sheets.Add("coin_collect");
            }

            if (WeatherKinds.TryParse(id, out WeatherKind kind))
            {
                AddIfAny(sheets, Landed(kind));
                AddIfAny(sheets, Band(kind));
                if (kind == WeatherKind.Flood)
                {
                    sheets.Add("water_ripple");
                }

                continue;
            }

            AddIfAny(sheets, Used(id));
            AddIfAny(sheets, Cleared(id));
            AddIfAny(sheets, Burst(id));
            if (HazardSkin(new ArcadeTile { Id = 0, Die = 0, Face = "A", Modifier = ModifierCatalog.Default.TryGet(id, out TileModifier? modifier) ? modifier : null }) is { } skin)
            {
                sheets.Add(skin.Sheet);
            }

            if (id == LavaModifier.ModifierId)
            {
                // Lava sets its neighbors burning, and they burn to Ash.
                sheets.UnionWith(["dragon_burning_tile_loop", "burn_to_ash", "ash_tile"]);
            }

            switch (id)
            {
                case FrozenModifier.ModifierId:
                    sheets.UnionWith(_iceStages);
                    sheets.Add("ice_melt");
                    break;
                case VineModifier.ModifierId:
                    sheets.Add("vine_overgrow");
                    break;
                case ClockModifier.ModifierId:
                    sheets.Add("clock_tick_loop");
                    break;
                case CoinModifier.ModifierId:
                    sheets.Add(FxSpriteNames.CoinSpin);
                    sheets.Add(FxSpriteNames.CoinCollect);
                    break;
                case LockedModifier.ModifierId:
                    sheets.UnionWith([ChainSkin, ChainBreak]);
                    break;
                default:
                    break;
            }
        }

        return [.. sheets];
    }

    private static void AddIfAny(SortedSet<string> sheets, string? sheet)
    {
        if (sheet is not null)
        {
            sheets.Add(sheet);
        }
    }
}
