// <copyright file="IntroCardViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.App.Effects;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Engine;

/// <summary>
/// The intro card on the Arcade game screen: a mechanic the player hasn't met, shown before the clock runs (or while it
/// waits, in an Endless wave), with its animated preview, what it does and how to beat it. Closing it moves on to the
/// next card or starts the clock.
/// </summary>
public sealed class IntroCardViewModel : ViewModelBase
{
    /// <summary>The start of a preview the card shows as a demo, not a sheet.</summary>
    public const string DemoPrefix = "tile:";

    // The mechanics whose sheet lets its tile show through.
    private static readonly HashSet<string> _overlays = new(StringComparer.Ordinal)
    {
        FrozenModifier.ModifierId,
        VineModifier.ModifierId,
        LavaModifier.ModifierId,
        LightningModifier.ModifierId,
        LockedModifier.ModifierId,
    };

    /// <summary>
    /// Initializes a new instance of the <see cref="IntroCardViewModel"/> class.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <param name="number">Its place among the cards shown together, from 1.</param>
    /// <param name="count">How many cards show together.</param>
    /// <param name="close">What closing it does.</param>
    public IntroCardViewModel(IntroCard card, int number, int count, Action close)
    {
        ArgumentNullException.ThrowIfNull(close);
        Card = card ?? throw new ArgumentNullException(nameof(card));
        Number = number;
        Count = count;
        CloseCommand = new RelayCommand(close);
    }

    /// <summary>Gets the card.</summary>
    public IntroCard Card { get; }

    /// <summary>Gets the card's place among the cards shown together, from 1.</summary>
    public int Number { get; }

    /// <summary>Gets how many cards show together.</summary>
    public int Count { get; }

    /// <summary>Gets the mechanic's name.</summary>
    public string Name => Card.Name;

    /// <summary>Gets what the mechanic does.</summary>
    public string Does => Card.Does;

    /// <summary>Gets how to beat or use it.</summary>
    public string Tip => Card.Tip;

    /// <summary>Gets the sheet the card plays as its preview.</summary>
    public string Preview => Card.Preview;

    /// <summary>
    /// Gets the sheet that dresses the preview's tile, or <see langword="null"/> for a mechanic the engine draws without a
    /// sheet (a Spinner's flip, a Fading tile's fade, the board turn), which the card shows as a small demo instead, and
    /// for a boss, which the card shows as a <see cref="Portrait"/>.
    /// </summary>
    public string? PreviewSheet => HasSheet && !IsBoss ? Card.Preview : null;

    /// <summary>
    /// Gets how the tile's sheet plays: as the tile's badge does on the board, otherwise looping, so a one-shot (a shatter,
    /// a melt) shows again and again while the card is open, and under reduced motion holds one still frame, its first.
    /// </summary>
    public SpriteClip PreviewClip => Badge?.Clip ?? SpriteClip.Loop;

    /// <summary>
    /// Gets the corner box the sheet plays in, for a tile that wears a badge (a Coin, a Clock, a Gem), or
    /// <see langword="null"/> for a sheet that covers its tile.
    /// </summary>
    public BadgeBox? PreviewBox => Badge?.Box;

    /// <summary>Gets a value indicating whether the card shows a tile: one with a sheet, a Spinner or a Fading tile.</summary>
    public bool IsTile => PreviewSheet is not null || Demo is "spinner" or "fading";

    /// <summary>
    /// Gets a value indicating whether the tile shows its face and letter, as on the board: under a badge, under art that
    /// lets them through (chains, ice, vines), and where there is no art. Alone, a badge or a chain would float on the card.
    /// </summary>
    public bool ShowsFace => IsTile && (PreviewSheet is null || Badge is not null || _overlays.Contains(Card.Id));

    /// <summary>
    /// Gets what the card shows whole, fitted to its width: a boss, whose art is drawn many tiles wide on the board; or
    /// <see langword="null"/> for anything else.
    /// </summary>
    public BossAct? Portrait => HasSheet && IsBoss ? new BossAct(BossActKind.Idle, Card.Preview, SpriteClip.Loop, Number, 0) : null;

    /// <summary>Gets the illustrated emblem of a campaign mechanic.</summary>
    public string? PreviewIcon => Card.Preview.StartsWith("icon:", StringComparison.Ordinal) ? Card.Preview[5..] : null;

    /// <summary>
    /// Gets the demo the card shows for a mechanic without a sheet: "spinner", "fading" or "board-turn" (its preview
    /// reads "tile:" and the mechanic), or <see langword="null"/>.
    /// </summary>
    public string? Demo => Card.Preview.StartsWith(DemoPrefix, StringComparison.Ordinal) ? Card.Preview[DemoPrefix.Length..] : null;

    /// <summary>Gets the eyebrow over the name: what kind of thing the card is about, with the count when several show together.</summary>
    public string Eyebrow
    {
        get
        {
            string kind = Card.Id switch
            {
                _ when WeatherKinds.TryParse(Card.Id, out _) => "Weather",
                _ when ArcadeCatalog.Default.Worlds.Any(w => w.Levels.Count > 0 && w.Levels[^1].Boss?.Id == Card.Id) => "Boss encounter",
                _ when Card.Id.StartsWith("spell-", StringComparison.Ordinal) => "Spell-word",
                _ when Card.Id.StartsWith("visit-", StringComparison.Ordinal) => "Visitor",
                _ => "New tile",
            };
            return Count > 1 ? string.Create(CultureInfo.InvariantCulture, $"{kind} · {Number} of {Count}") : kind;
        }
    }

    /// <summary>Gets the close button's label: "Next" while more cards follow, else "Play".</summary>
    public string CloseText => Number < Count ? "Next" : "Play";

    /// <summary>Gets the command that closes the card.</summary>
    public RelayCommand CloseCommand { get; }

    private bool HasSheet => Demo is null && PreviewIcon is null;

    private bool IsBoss => BossArt.For(Card.Id) is not null;

    private (string Sheet, SpriteClip Clip, BadgeBox Box)? Badge => ArcadeTileArt.BadgeOf(Card.Id);
}
