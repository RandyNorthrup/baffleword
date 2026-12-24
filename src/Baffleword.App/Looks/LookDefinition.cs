// <copyright file="LookDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Collections.Frozen;
using Avalonia.Media;

/// <summary>
/// One look, as its look.json describes it (validated by <see cref="LookCatalogLoader"/>): what it dresses, which play
/// styles may pick it (and in which season), its scene, frames, ambient particles (a preset or its own sheet), color
/// tokens and celebration settings, in every theme variant it has.
/// </summary>
public sealed class LookDefinition
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LookDefinition"/> class.
    /// </summary>
    /// <param name="id">The id: the look's folder name.</param>
    /// <param name="name">The name players see in the scape picker.</param>
    /// <param name="kind">What the look dresses.</param>
    /// <param name="isPlaceholder">Whether the art is a placeholder awaiting the real art.</param>
    /// <param name="styles">The scape families that may pick it (scapes only).</param>
    /// <param name="defaultFor">The scape families it is the default scape of.</param>
    /// <param name="variants">The theme variants it has art and colors for.</param>
    /// <param name="ambientPresetId">The ambient particle preset, or <see langword="null"/> when the look has its own particles.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="frames">Every frame slot's frame.</param>
    /// <param name="colors">The color tokens of each variant.</param>
    /// <param name="folder">The look's folder.</param>
    /// <param name="title">The title screen the look dresses (menu looks only), or <see langword="null"/>.</param>
    /// <param name="particles">The look's own particles, or <see langword="null"/> when it names a preset.</param>
    /// <param name="celebration">How the look shows the celebration set, or <see langword="null"/> (the menu look).</param>
    /// <param name="season">The season of a seasonal scape, or <see langword="null"/> for every other look.</param>
    public LookDefinition(
        string id,
        string name,
        LookKind kind,
        bool isPlaceholder,
        IEnumerable<ScapeFamily> styles,
        IEnumerable<ScapeFamily> defaultFor,
        IEnumerable<LookVariant> variants,
        string? ambientPresetId,
        LookSceneDefinition scene,
        IReadOnlyDictionary<LookFrameSlot, LookFrameDefinition> frames,
        IReadOnlyDictionary<LookVariant, IReadOnlyDictionary<string, Color>> colors,
        string folder,
        LookTitleDefinition? title = null,
        LookParticles? particles = null,
        LookCelebration? celebration = null,
        LookSeason? season = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(styles);
        ArgumentNullException.ThrowIfNull(defaultFor);
        ArgumentNullException.ThrowIfNull(variants);
        if (string.IsNullOrWhiteSpace(ambientPresetId) == particles is null)
        {
            throw new ArgumentException("A look names an ambient preset or has its own particles, not both and not neither.", nameof(ambientPresetId));
        }

        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(frames);
        ArgumentNullException.ThrowIfNull(colors);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        Id = id;
        Name = name;
        Kind = kind;
        IsPlaceholder = isPlaceholder;
        Styles = styles.ToFrozenSet();
        DefaultFor = defaultFor.ToFrozenSet();
        Variants = [.. variants.Distinct().Order()];
        AmbientPresetId = ambientPresetId;
        Scene = scene;
        Frames = frames.ToFrozenDictionary();
        Colors = colors.ToFrozenDictionary(pair => pair.Key, pair => (IReadOnlyDictionary<string, Color>)pair.Value.ToFrozenDictionary(StringComparer.Ordinal));
        Folder = folder;
        Title = title;
        Particles = particles;
        Celebration = celebration;
        Season = season;
    }

    /// <summary>Gets the id: the look's folder name, for example <c>tabletop</c>.</summary>
    public string Id { get; }

    /// <summary>Gets the name players see in the scape picker.</summary>
    public string Name { get; }

    /// <summary>Gets what the look dresses.</summary>
    public LookKind Kind { get; }

    /// <summary>Gets a value indicating whether the art is a placeholder awaiting the real art.</summary>
    public bool IsPlaceholder { get; }

    /// <summary>Gets the scape families that may pick the look; empty for the menu look and worlds.</summary>
    public FrozenSet<ScapeFamily> Styles { get; }

    /// <summary>Gets the scape families the look is the default scape of.</summary>
    public FrozenSet<ScapeFamily> DefaultFor { get; }

    /// <summary>Gets the theme variants the look has, light first.</summary>
    public IReadOnlyList<LookVariant> Variants { get; }

    /// <summary>Gets the ambient particle preset, or <see langword="null"/> when the look has its own particles.</summary>
    public string? AmbientPresetId { get; }

    /// <summary>Gets the look's own particles, or <see langword="null"/> when it names an ambient preset.</summary>
    public LookParticles? Particles { get; }

    /// <summary>Gets how the look shows the celebration set, or <see langword="null"/> (the menu look).</summary>
    public LookCelebration? Celebration { get; }

    /// <summary>Gets the season of a seasonal scape, or <see langword="null"/> for every other look.</summary>
    public LookSeason? Season { get; }

    /// <summary>Gets the scene.</summary>
    public LookSceneDefinition Scene { get; }

    /// <summary>Gets every frame slot's frame.</summary>
    public FrozenDictionary<LookFrameSlot, LookFrameDefinition> Frames { get; }

    /// <summary>Gets the color tokens of each variant.</summary>
    public FrozenDictionary<LookVariant, IReadOnlyDictionary<string, Color>> Colors { get; }

    /// <summary>Gets the look's folder.</summary>
    public string Folder { get; }

    /// <summary>Gets the title screen the look dresses, or <see langword="null"/> (every look but a menu look).</summary>
    public LookTitleDefinition? Title { get; }

    /// <summary>
    /// Gets the variant the look shows in a theme: the theme's own variant when the look has it, otherwise the one it has.
    /// </summary>
    /// <param name="theme">The theme variant the app shows.</param>
    /// <returns>The look's variant for that theme.</returns>
    public LookVariant VariantFor(LookVariant theme) => Variants.Contains(theme) ? theme : Variants[0];

    /// <inheritdoc/>
    public override string ToString() => Id;
}
