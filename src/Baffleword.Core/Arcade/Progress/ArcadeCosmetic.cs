// <copyright file="ArcadeCosmetic.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>A permanent board finish or tracing effect earned by reaching its campaign world.</summary>
/// <param name="Id">Stable identifier stored in the player's settings.</param>
/// <param name="Name">Player-facing name.</param>
/// <param name="WorldId">The world that unlocks it, or null for the original world style.</param>
/// <param name="IsTrail">Whether this changes the trace rather than the dice.</param>
/// <param name="IsMastery">Whether the world must be cleared with all its stars.</param>
/// <param name="Relic">Keepsake exchanged for a crafted style.</param>
/// <param name="Cost">Number of keepsakes needed.</param>
public sealed record ArcadeCosmetic(string Id, string Name, string? WorldId, bool IsTrail = false, bool IsMastery = false, string? Relic = null, int Cost = 0)
{
    /// <summary>Gets the game's board styles in unlock order.</summary>
    public static IReadOnlyList<ArcadeCosmetic> All { get; } =
    [
        new("world-tiles", "World Tiles", null),
        new("world-trail", "World Trail", null, true),
        new("glacier-glass", "Glacier Glass", "glacier"),
        new("frost", "Snow Crystals", "glacier", true),
        new("ember-slate", "Ember Slate", "caldera"),
        new("embers", "Drifting Embers", "caldera", true),
        new("storm", "Forked Lightning", "storm", true),
        new("brass", "Clockwork Brass", "foundry"),
        new("moonstone", "Library Moonstone", "library"),
        new("starlight", "Starlight", "void", true),
        new("pixels", "Neon Pixel", "neon"),
        new("prism", "Prismatic Tide", "atlantis", true),
        new("candy", "Carnival Candy", "amusement"),
        new("dragon-scale", "Dragon Scales", "caldera", true, Relic: "Dragon scale", Cost: 3),
        new("silk-weave", "Silk Weave", "library", true, Relic: "Spider silk", Cost: 3),
        new("gold-leaves", "Golden Leaves", "meadow", true, Relic: "Golden leaf", Cost: 5),
        new("claw-marks", "Moonlit Claws", "jungle", true, Relic: "Panther fang", Cost: 3),
        .. ArcadeCatalog.Default.Worlds.Select(world => new ArcadeCosmetic("mastery-" + world.Id, world.Name + " Gold", world.Id, IsMastery: true)),
    ];

    /// <summary>Gets the alternate player-level unlock for a regular finish.</summary>
    public int UnlockLevel => WorldId is null || IsMastery ? 0 : ArcadeCatalog.Default.GetWorld(WorldId).Order + 1;

    /// <summary>Gets the number of permanent rewards unlocked by a campaign save.</summary>
    /// <param name="progress">Saved stars and reached worlds.</param>
    /// <param name="playerLevel">The current player level.</param>
    /// <returns>The number earned, excluding the two defaults.</returns>
    public static int EarnedCount(WorldProgress progress, int playerLevel = 1)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return All.Count(option => option.Relic is null && option.WorldId is { } id && progress.Find(id) is { } standing &&
            (option.IsMastery ? standing.MaximumStars > 0 && standing.Stars == standing.MaximumStars : standing.IsReached || playerLevel >= option.UnlockLevel));
    }
}
