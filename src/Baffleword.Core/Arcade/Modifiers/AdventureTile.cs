// <copyright file="AdventureTile.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>Collectibles and hazards with counterplay through a word or its neighboring spaces.</summary>
public sealed class AdventureTile : TileModifier
{
    private AdventureTile(string id, ModifierKind kind) : base(id, kind)
    {
    }

    /// <summary>Gets the extra stage tiles and the flower a seed grows.</summary>
    public static IReadOnlyList<AdventureTile> All { get; } =
    [
        .. new[] { "chest", "egg", "seed", "blossom", "pinata", "magnet", "echo", "prism", "firefly" }.Select(id => new AdventureTile(id, ModifierKind.Bonus)),
        .. new[] { "mimic", "stone", "fog", "mirage", "icicle", "thorn" }.Select(id => new AdventureTile(id, ModifierKind.Hazard)),
    ];

    /// <inheritdoc/>
    public override ModifierState InitialState => Id is "egg" or "pinata" ? new ModifierState(3, TimeSpan.Zero) : default;

    /// <inheritdoc/>
    public override bool BlocksSelection(ModifierState state) => Id == "stone";

    /// <inheritdoc/>
    public override bool StaysWhenUsed(ModifierState state) => Id is "chest" or "egg" or "pinata";

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var cue = new AdventureActionEffect(context.Position, Id);
        return Id switch
        {
            "chest" when context.Word.Length >= 6 => [new BurstEffect(context.Position), new CoinsEffect(4 + context.Random.NextInt(7)), new ChargeConsumableEffect(context.Random.NextDouble()), cue],
            "mimic" when context.Word.Length < 6 => [new TimeChangeEffect(TimeSpan.FromSeconds(-4)), cue],
            "mimic" => [new CoinsEffect(8), new ScoreBonusEffect(180), cue],
            "seed" => [.. context.Board.NeighborsOf(context.Position).Where(p => context.Board.TileAt(p).Modifier is null && !context.Path.Contains(p)).Select(p => new PlaceModifierEffect(p, "blossom")), cue],
            "blossom" => [new ScoreBonusEffect(40 * context.Tile.Face.Length), cue],
            "pinata" when context.Tile.ModifierState.Charges <= 1 => [new BurstEffect(context.Position), new CoinsEffect(10), new ScoreBonusEffect(200), cue],
            "pinata" => [new SetModifierStateEffect(context.Position, context.Tile.ModifierState with { Charges = context.Tile.ModifierState.Charges - 1 }), cue],
            "magnet" or "echo" => [cue],
            "thorn" => [new TimeChangeEffect(TimeSpan.FromSeconds(-2)), cue],
            "firefly" => [new TimeChangeEffect(TimeSpan.FromSeconds(2)), cue],
            "prism" => [
                new ScoreBonusEffect(15 * context.Path.Count * context.Board.NeighborsOf(context.Position).Count),
                .. context.Board.NeighborsOf(context.Position).Select(p => new AdventureActionEffect(p, Id))
            ],
            _ => [],
        };
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnNeighborUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Id switch
        {
            "stone" when context.Word.Length >= 6 => [new ClearModifierEffect(context.Position), new AdventureActionEffect(context.Position, Id)],
            "fog" => [new ClearModifierEffect(context.Position), new AdventureActionEffect(context.Position, Id)],
            "egg" when context.Tile.ModifierState.Charges <= 1 => [new ClearModifierEffect(context.Position), new PlaceModifierEffect(context.Position, "gem"), new AdventureActionEffect(context.Position, Id)],
            "egg" => [new SetModifierStateEffect(context.Position, context.Tile.ModifierState with { Charges = context.Tile.ModifierState.Charges - 1 })],
            _ => [],
        };
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Id == "icicle" && context.Tile.ModifierState.Elapsed >= TimeSpan.FromSeconds(9)
            ? [new ClearModifierEffect(context.Position), new AdventureActionEffect(context.Position, Id)]
            : [];
    }
}
