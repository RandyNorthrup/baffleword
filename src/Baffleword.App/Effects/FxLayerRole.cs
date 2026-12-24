// <copyright file="FxLayerRole.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using System.Collections.Frozen;
using System.Collections.Immutable;
using Baffleword.Fx;
using Baffleword.Fx.Engine;

/// <summary>
/// What one effects layer on screen draws: the presets its engine knows and the effect events it receives.
/// </summary>
/// <remarks>
/// The board uses two layers so the letters stay readable: <see cref="BoardUnderlay"/> sits between the tile faces
/// and the letters (path trail and select pops), <see cref="BoardOverlay"/> sits above everything (word bursts,
/// invalid shakes, score pops). The arcade board adds <see cref="ArcadeOverlay"/> above both, for its sprite sheets and
/// flying coins. Each engine only holds its own presets, so an event that reaches a layer without the matching preset
/// draws nothing there, and warm-up only renders what the layer can show.
/// </remarks>
public sealed class FxLayerRole
{
    private FxLayerRole(string name, ImmutableArray<FxEffectPreset> presets, IEnumerable<FxCommandKind> effects)
    {
        Name = name;
        Presets = presets;
        Effects = effects.ToFrozenSet();
    }

    /// <summary>
    /// Gets the layer between the tile faces and the letters: the selection-path trail, the tile-select pop, the hint
    /// glow pulse and ghost trail, the Cipher reveal rings and the Arcade weather's particles, so neither a hint, a
    /// reveal nor a raindrop ever hides a letter. It also receives accepted and rejected words, which tint the trail as
    /// it fades.
    /// </summary>
    public static FxLayerRole BoardUnderlay { get; } = new(
        "board-underlay",
        [ClassicPresets.TileSelect, ClassicPresets.PathTrail, ClassicPresets.HintPulse, ClassicPresets.HintTrail, ClassicPresets.CipherReveal, .. WeatherPresets.All],
        [
            FxCommandKind.SetAmbient,
            FxCommandKind.TileSelected,
            FxCommandKind.PathUpdated,
            FxCommandKind.WordAccepted,
            FxCommandKind.WordRejected,
            FxCommandKind.HintPulse,
            FxCommandKind.HintTrail,
            FxCommandKind.TilesRevealed,
        ]);

    /// <summary>
    /// Gets the layer above the letters: the valid-word burst, the invalid-word shake and the floating score.
    /// </summary>
    public static FxLayerRole BoardOverlay { get; } = new(
        "board-overlay",
        [ClassicPresets.WordBurst, ClassicPresets.InvalidShake, ClassicPresets.ScoreFloat],
        [FxCommandKind.WordAccepted, FxCommandKind.WordRejected, FxCommandKind.ScorePopped]);

    /// <summary>
    /// Gets the window-level layer above the achievement toasts: the achievement sparkle.
    /// </summary>
    public static FxLayerRole Toast { get; } = new(
        "toast",
        [ClassicPresets.AchievementSparkle],
        [FxCommandKind.AchievementSparkle]);

    /// <summary>
    /// Gets the arcade's layer above the tiles and the board's own effects: sprite one-shots over tiles (a Gold tile's
    /// burst, a wildcard's reveal, a bomb's blast), coins flying from a tile to the HUD with their sparkles, a blast's
    /// sparks, shake and hit-stop, the leaves of a cut vine or a gust, and the consumables' and the tricks' particles (a time
    /// ripple, frost, a clock burst, dice, swap sparks, a fading tile's wisps). Its engine draws from the sprite library and its
    /// particles from the leaf sheet (<see cref="CreateEngineOptions(bool, SpriteLibrary?, FxParticleSheet?)"/>). Tile
    /// skins under a letter are drawn by the board's tiles, never here.
    /// </summary>
    public static FxLayerRole ArcadeOverlay { get; } = new(
        "arcade-overlay",
        [ArcadePresets.CoinSparkle, ArcadePresets.BombBlast, ArcadePresets.BossImpact, ArcadePresets.VineLeaves, ArcadePresets.GustLeaves, .. ConsumablePresets.All],
        [FxCommandKind.SpritePlayed, FxCommandKind.CoinsFlown, FxCommandKind.PresetPlayed]);

    /// <summary>Gets the role name, for diagnostics.</summary>
    public string Name { get; }

    /// <summary>Gets the presets the layer's engine holds, in warm-up order.</summary>
    public ImmutableArray<FxEffectPreset> Presets { get; }

    /// <summary>Gets the effect events the layer receives; preference and control commands always reach it.</summary>
    public FrozenSet<FxCommandKind> Effects { get; }

    /// <summary>
    /// Creates a preset library holding exactly this role's presets.
    /// </summary>
    /// <returns>A new library.</returns>
    public FxPresetLibrary CreateLibrary()
    {
        var library = new FxPresetLibrary();
        foreach (FxEffectPreset preset in Presets)
        {
            library.Register(preset);
        }

        return library;
    }

    /// <summary>
    /// Creates the engine options of a layer in this role.
    /// </summary>
    /// <param name="warmupOnFirstFrame">
    /// Whether the engine warms up on its first frame; off for layers whose host asks for warm-up itself.
    /// </param>
    /// <param name="sprites">The sprite sheets the layer plays, or <see langword="null"/> for none.</param>
    /// <param name="particles">The sheet its particles may draw their frames from, or <see langword="null"/> for none.</param>
    /// <returns>The engine options.</returns>
    public FxEngineOptions CreateEngineOptions(bool warmupOnFirstFrame, SpriteLibrary? sprites = null, FxParticleSheet? particles = null) => new()
    {
        Presets = CreateLibrary(),
        WarmupOnFirstFrame = warmupOnFirstFrame,
        Sprites = sprites,
        ParticleSheet = particles,
    };

    /// <inheritdoc/>
    public override string ToString() => Name;
}
