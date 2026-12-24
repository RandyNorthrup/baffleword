// <copyright file="CampaignTile.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>Rules for the regional tiles introduced by campaign worlds five through twelve.</summary>
public sealed class CampaignTile : TileModifier
{
    private static readonly string[] _bonusIds = ["scarab", "cog", "rune", "star", "high-score", "golden-idol", "glyph", "pearl-clam", "golden-ticket", "turtle"];

    private CampaignTile(string id)
        : base(id, _bonusIds.Contains(id, StringComparer.Ordinal) ? ModifierKind.Bonus : ModifierKind.Hazard)
    {
    }

    /// <summary>Gets the regional modifiers, in campaign order.</summary>
    public static IReadOnlyList<CampaignTile> All { get; } =
    [
        .. new[]
        {
            "buried-sand", "quicksand", "scarab", "gear", "conveyor", "cog", "mirror", "rune", "curse", "web",
            "black-hole", "star", "retro-tv", "glitch", "pixel", "high-score", "thorn-vine", "canopy", "river-current",
            "dart", "golden-idol", "glyph", "bubble", "ink", "pearl-clam", "tentacle", "balloon", "cotton-candy",
            "golden-ticket", "pie", "carousel", "turtle",
        }.Select(id => new CampaignTile(id)),
    ];

    /// <inheritdoc/>
    public override LetterRule LetterRule => Id == "scarab" ? LetterRule.AnyLetter : LetterRule.Face;

    /// <inheritdoc/>
    public override int WordMultiplier => Id switch { "high-score" or "mirror" => 2, "golden-idol" => 3, _ => 1 };

    /// <inheritdoc/>
    public override ModifierState InitialState => new(Id switch { "web" or "cotton-candy" or "thorn-vine" or "buried-sand" => 2, _ => 1 }, TimeSpan.Zero);

    /// <inheritdoc/>
    public override bool BlocksSelection(ModifierState state) => Id is "buried-sand" or "thorn-vine" or "tentacle" or "glitch" || (Id == "pixel" && HidesFace(state));

    /// <inheritdoc/>
    public override bool StaysWhenUsed(ModifierState state) => (Id is "web" or "cotton-candy" && state.Charges > 1) || (Id == "retro-tv" && state.ChannelHold <= TimeSpan.Zero);

    /// <inheritdoc/>
    public override int MultiplierFor(ModifierState state) => Id == "retro-tv" && state.Charges % 3 == 0 ? 2 : WordMultiplier;

    /// <summary>Returns whether an environmental effect hides this face at its current age.</summary>
    /// <param name="state">Current tile state.</param>
    /// <returns>Whether the face is obscured.</returns>
    public bool HidesFace(ModifierState state) => Id switch
    {
        "ink" or "pie" or "curse" => true,
        "canopy" or "pixel" => (int)state.Elapsed.TotalSeconds % 5 >= 3,
        _ => false,
    };

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Id switch
        {
            "rune" => [new ScoreBonusEffect(30 * context.Word.Length)],
            "star" => StarBonus(context),
            "retro-tv" => Television(context),
            "black-hole" => [new ScoreBonusEffect(150), new AdventureActionEffect(context.Position, "black-hole")],
            "golden-idol" => [new CoinsEffect(8), new AdventureActionEffect(context.Position, "idol")],
            "dart" => TrapNeighbors(context, StunnedModifier.ModifierId, 2),
            "glyph" when context.Path.Count(p => context.Board.TileAt(p).Has("glyph")) >= 3 => [new CoinsEffect(4)],
            "pearl-clam" => [new CoinsEffect(3), new ChargeConsumableEffect(context.Random.NextDouble())],
            "turtle" => [new TimeChangeEffect(TimeSpan.FromSeconds(5))],
            "golden-ticket" => [new ChargeConsumableEffect(context.Random.NextDouble())],
            "web" or "cotton-candy" when StaysWhenUsed(context.Tile.ModifierState) => [new SetModifierStateEffect(context.Position, new ModifierState(1, TimeSpan.Zero))],
            _ => [],
        };
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnNeighborUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Id switch
        {
            "thorn-vine" when context.Tile.ModifierState.Charges > 1 => [new SetModifierStateEffect(context.Position, new ModifierState(1, TimeSpan.Zero))],
            "glitch" => [new ClearModifierEffect(context.Position), new ScoreBonusEffect(100)],
            "buried-sand" or "thorn-vine" or "tentacle" or "ink" or "pie" => [new ClearModifierEffect(context.Position)],
            "black-hole" when context.Word.Length >= 5 => [new ClearModifierEffect(context.Position), new ScoreBonusEffect(225)],
            "curse" when context.Word.Length >= 4 => [new ClearModifierEffect(context.Position)],
            _ => [],
        };
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(context);
        double seconds = context.Tile.ModifierState.Elapsed.TotalSeconds;
        if (Id == "retro-tv" && context.Tile.ModifierState.ChannelHold > TimeSpan.Zero)
        {
            TimeSpan left = context.Tile.ModifierState.ChannelHold - elapsed;
            return [new SetModifierStateEffect(context.Position, context.Tile.ModifierState with { ChannelHold = left > TimeSpan.Zero ? left : TimeSpan.Zero, Elapsed = TimeSpan.Zero })];
        }

        if (Id is "canopy" or "pixel" && HidesFace(context.Tile.ModifierState) != HidesFace(context.Tile.ModifierState with { Elapsed = context.Tile.ModifierState.Elapsed - elapsed }))
        {
            return [new TileFadedEffect(context.Position)];
        }

        int interval = Id switch
        {
            "retro-tv" => 3,
            "glitch" or "bubble" or "quicksand" => 6,
            "gear" or "river-current" or "conveyor" or "carousel" => 10,
            "black-hole" or "thorn-vine" or "balloon" => 12,
            _ => 0,
        };
        if (interval == 0 || seconds < interval)
        {
            return [];
        }

        var reset = new SetModifierStateEffect(context.Position, context.Tile.ModifierState with { Elapsed = TimeSpan.FromSeconds(seconds % interval), Charges = Id == "retro-tv" ? context.Tile.ModifierState.Charges + 1 : context.Tile.ModifierState.Charges });
        TilePosition here = context.Position;
        ArcadeBoard board = context.Board;
        return Id switch
        {
            "gear" => [reset, CycleTilesEffect.Gear(board, here)],
            "carousel" => [reset, CycleTilesEffect.Rim(board)],
            "conveyor" => [reset, CycleTilesEffect.Row(board, here.Row)],
            "river-current" => [reset, CycleTilesEffect.Column(board, here.Column)],
            "bubble" when here.Row > 0 => [reset, new CycleTilesEffect([here, new TilePosition(here.Row - 1, here.Column)])],
            "bubble" => [new ClearModifierEffect(here)],
            "retro-tv" or "glitch" when TileFaces.Other(board, context.Tile, context.Random) is { } face => [reset, new ChangeFaceEffect(here, face)],
            "quicksand" => [new ClearModifierEffect(here), new PlaceModifierEffect(here, "buried-sand")],
            "black-hole" => [reset, .. SwallowNeighbor(context)],
            "thorn-vine" when board.Count(Id) < 4 => [reset, .. TrapNeighbors(context, Id, 1)],
            "balloon" when TileFaces.Other(board, context.Tile, context.Random) is { } replacement => [new ClearModifierEffect(here), new ChangeFaceEffect(here, replacement)],
            _ => [reset],
        };
    }

    private static IReadOnlyList<ModifierEffect> StarBonus(ModifierContext context)
    {
        TilePosition[] stars = [.. context.Path.Where(p => context.Board.TileAt(p).Has("star")).Distinct()];
        if (stars.Length >= 3 && context.Position == stars[0])
        {
            return [new ScoreBonusEffect(825), new AdventureActionEffect(context.Position, "constellation")];
        }

        return [new ScoreBonusEffect(75)];
    }

    private static List<ModifierEffect> Television(ModifierContext context)
    {
        ModifierState state = context.Tile.ModifierState;
        var result = new List<ModifierEffect>();
        if (state.Charges % 3 == 0)
        {
            result.Add(new CoinsEffect(3));
        }

        if (state.ChannelHold > TimeSpan.Zero)
        {
            result.Add(new AdventureActionEffect(context.Position, "crt-off"));
        }
        else
        {
            result.Add(new SetModifierStateEffect(context.Position, state with { ChannelHold = TimeSpan.FromSeconds(10), Elapsed = TimeSpan.Zero }));
            result.Add(new AdventureActionEffect(context.Position, "tv-tuned"));
        }

        return result;
    }

    private static IReadOnlyList<ModifierEffect> SwallowNeighbor(ModifierContext context)
    {
        TilePosition[] nearby = [.. context.Board.NeighborsOf(context.Position).Where(p => TileFaces.IsPlain(context.Board.TileAt(p)))];
        if (nearby.Length == 0)
        {
            return [];
        }

        TilePosition square = nearby[context.Random.NextInt(nearby.Length)];
        string? face = TileFaces.Other(context.Board, context.Board.TileAt(square), context.Random);
        return face is null ? [] : [new ChangeFaceEffect(square, face), new AdventureActionEffect(square, "gravity-pull")];
    }

    private static List<ModifierEffect> TrapNeighbors(ModifierContext context, string modifier, int maximum)
    {
        List<TilePosition> free = [.. context.Board.NeighborsOf(context.Position).Where(p => !context.Path.Contains(p) && TileFaces.IsPlain(context.Board.TileAt(p)))];
        List<ModifierEffect> changes = [];
        while (free.Count > 0 && changes.Count < maximum)
        {
            int index = context.Random.NextInt(free.Count);
            changes.Add(new PlaceModifierEffect(free[index], modifier));
            free.RemoveAt(index);
        }

        return changes;
    }
}
