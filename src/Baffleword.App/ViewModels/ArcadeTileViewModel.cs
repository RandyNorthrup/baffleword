// <copyright file="ArcadeTileViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.App.Effects;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Engine;

/// <summary>
/// One tile on the Arcade board. A tile keeps its id for as long as it is on the board, so the screen can follow it
/// as it falls; a burst tile stays a moment (<see cref="IsBursting"/>) while it pops, then leaves.
/// </summary>
public sealed class ArcadeTileViewModel : ViewModelBase
{
    /// <summary>The text a wildcard tile shows until a word gives it a letter.</summary>
    public const string WildcardText = "?";

    private int _row;
    private int _column;
    private string _letter = string.Empty;
    private string _face = string.Empty;
    private bool _isGold;
    private bool _isWildcard;
    private bool _isBlocked;
    private bool _isSelected;
    private bool _isHinted;
    private bool _isGoalLit;
    private bool _mirageDispelled;
    private bool _inspected;
    private bool _tuned;
    private bool _visitorMark;
    private bool _occupied;
    private string? _visitorSkin;
    private bool _flame;
    private bool _isBursting;
    private bool _isRevealed;
    private bool _isSubmerged;
    private bool _isMarked;
    private bool _isFuseShort;
    private bool _isFaded;
    private bool _isTargetable;
    private bool _isPicked;
    private bool _isRodTarget;
    private string? _modifierId;
    private int _charges;
    private string? _overSkin;
    private SpriteClip? _overSkinClip;
    private string? _badge;
    private SpriteClip? _badgeClip;
    private BadgeBox? _badgeBox;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeTileViewModel"/> class.
    /// </summary>
    /// <param name="tile">The tile.</param>
    /// <param name="position">Its square.</param>
    /// <param name="step">The distance from one square to the next on screen (a tile and its gap), in pixels.</param>
    /// <param name="isSubmerged">Whether the flood's water covers its square.</param>
    /// <param name="tiles">The tiles' tuning its skins follow (a bomb's fuse runs short in its last part); the shipped
    /// tuning's when <see langword="null"/>.</param>
    public ArcadeTileViewModel(ArcadeTile tile, TilePosition position, double step, bool isSubmerged = false, TileTuning? tiles = null)
    {
        ArgumentNullException.ThrowIfNull(tile);
        Id = tile.Id;
        Step = step;
        Tuning = tiles ?? ArcadeTuning.Shipped.Tiles;
        Update(tile, position, isSubmerged);
    }

    /// <summary>Gets the tile's id.</summary>
    public int Id { get; }

    /// <summary>Gets the distance from one square to the next on screen, in pixels.</summary>
    public double Step { get; }

    /// <summary>Gets the tiles' tuning the tile's skins follow.</summary>
    public TileTuning Tuning { get; }

    /// <summary>Gets the tile's row (where it rests; it may still be falling there).</summary>
    public int Row
    {
        get
        {
            return _row;
        }

        private set
        {
            if (SetProperty(ref _row, value))
            {
                OnPropertyChanged(nameof(Top));
                OnPropertyChanged(nameof(SpokenName));
            }
        }
    }

    /// <summary>Gets the tile's column.</summary>
    public int Column
    {
        get
        {
            return _column;
        }

        private set
        {
            if (SetProperty(ref _column, value))
            {
                OnPropertyChanged(nameof(Left));
                OnPropertyChanged(nameof(SpokenName));
            }
        }
    }

    /// <summary>Gets where the tile rests on the board, from its left edge, in pixels.</summary>
    public double Left => Column * Step;

    /// <summary>Gets where the tile rests on the board, from its top edge, in pixels.</summary>
    public double Top => Row * Step;

    /// <summary>Gets the square the tile rests on.</summary>
    public TilePosition Position => new(Row, Column);

    /// <summary>Gets the die's face (upper case, "QU" for the Qu face).</summary>
    public string Face
    {
        get => _face;
        private set => SetProperty(ref _face, value);
    }

    /// <summary>Gets the text the tile shows: its letter ("QU" for the Qu face), or "?" for a wildcard.</summary>
    public string Letter
    {
        get
        {
            if (IsTelevision && IsBursting)
            {
                return string.Empty;
            }

            return ModifierId == "mirage" && !_mirageDispelled && !IsFaded && !IsSelected && Face.Length > 0
                ? ((char)('A' + ((Face[0] - 'A' + 7) % 26))).ToString(CultureInfo.InvariantCulture)
                : _letter;
        }

        private set
        {
            if (SetProperty(ref _letter, value))
            {
                OnPropertyChanged(nameof(SpokenName));
            }
        }
    }

    /// <summary>Gets a value indicating whether the tile is a Gold tile (it doubles a word's points).</summary>
    public bool IsGold
    {
        get => _isGold;
        private set => SetProperty(ref _isGold, value);
    }

    /// <summary>Gets a value indicating whether the tile is a wildcard (it stands for any letter).</summary>
    public bool IsWildcard
    {
        get => _isWildcard;
        private set => SetProperty(ref _isWildcard, value);
    }

    /// <summary>Gets a value indicating whether the tile can't be traced.</summary>
    public bool IsBlocked
    {
        get => _isBlocked;
        private set => SetProperty(ref _isBlocked, value);
    }

    /// <summary>Gets or sets a value indicating whether the tile is on the path being traced.</summary>
    public bool IsSelected
    {
        get
        {
            return _isSelected;
        }

        set
        {
            if (SetProperty(ref _isSelected, value) && ModifierId is "mirror" or "mirage")
            {
                OnPropertyChanged(nameof(Letter));
                OnPropertyChanged(nameof(ShowMirror));
                OnPropertyChanged(nameof(SpokenName));
            }
        }
    }

    /// <summary>Gets or sets a value indicating whether a Hint lights the tile.</summary>
    public bool IsHinted
    {
        get => _isHinted;
        set => SetProperty(ref _isHinted, value);
    }

    /// <summary>Gets a value indicating whether the tile burst and is popping before it leaves the board.</summary>
    public bool IsBursting
    {
        get
        {
            return _isBursting;
        }

        private set
        {
            if (SetProperty(ref _isBursting, value) && IsTelevision)
            {
                OnPropertyChanged(nameof(Letter));
            }
        }
    }

    /// <summary>Gets a value indicating whether this tile is marked by a visitor.</summary>
    public bool VisitorMark { get => _visitorMark; private set => SetProperty(ref _visitorMark, value); }

    /// <summary>Gets a value indicating whether a creature is standing on this tile.</summary>
    public bool Occupied { get => _occupied; private set => SetProperty(ref _occupied, value); }

    /// <summary>Gets the texture left on this space by an encounter.</summary>
    public string? VisitorSkin { get => _visitorSkin; private set => SetProperty(ref _visitorSkin, value); }

    /// <summary>Gets a value indicating whether scoring here earns a flame-word bonus.</summary>
    public bool Flame { get => _flame; private set => SetProperty(ref _flame, value); }

    /// <summary>Gets or sets a value indicating whether this board position has been lit by a valid word.</summary>
    public bool IsGoalLit { get => _isGoalLit; set => SetProperty(ref _isGoalLit, value); }

    /// <summary>Gets a value indicating whether a wildcard's letter was revealed by the word that used it.</summary>
    public bool IsRevealed
    {
        get => _isRevealed;
        private set => SetProperty(ref _isRevealed, value);
    }

    /// <summary>Gets a value indicating whether the flood's water covers the tile, so it can't be traced.</summary>
    public bool IsSubmerged
    {
        get
        {
            return _isSubmerged;
        }

        private set
        {
            if (SetProperty(ref _isSubmerged, value))
            {
                OnPropertyChanged(nameof(SpokenName));
            }
        }
    }

    /// <summary>Gets or sets a value indicating whether a coming wind gust has marked the tile's row or column.</summary>
    public bool IsMarked
    {
        get => _isMarked;
        set => SetProperty(ref _isMarked, value);
    }

    /// <summary>
    /// Gets a value indicating whether the tile is a bomb in its fuse's last seconds: its fuse burns faster and the tile
    /// takes an urgent red tint, held still under reduced motion.
    /// </summary>
    public bool IsFuseShort
    {
        get => _isFuseShort;
        private set => SetProperty(ref _isFuseShort, value);
    }

    /// <summary>Gets a value indicating whether the tile is a Spinner, whose letter turns every few seconds.</summary>
    public bool IsSpinner => ModifierId == SpinnerModifier.ModifierId;

    /// <summary>
    /// Gets a value indicating whether the tile is a Fading tile whose letter has faded: it shows "?" and still counts as
    /// its letter.
    /// </summary>
    public bool IsFaded
    {
        get => _isFaded;
        private set => SetProperty(ref _isFaded, value);
    }

    /// <summary>Gets or sets a value indicating whether a targeted consumable can take the tile (it is lit to pick).</summary>
    public bool IsTargetable
    {
        get => _isTargetable;
        set => SetProperty(ref _isTargetable, value);
    }

    /// <summary>Gets or sets a value indicating whether the tile is picked for a targeted consumable.</summary>
    public bool IsPicked
    {
        get => _isPicked;
        set => SetProperty(ref _isPicked, value);
    }

    /// <summary>Gets or sets a value indicating whether a Lightning Rod has picked the tile for the next storm.</summary>
    public bool IsRodTarget
    {
        get => _isRodTarget;
        set => SetProperty(ref _isRodTarget, value);
    }

    /// <summary>Gets a value indicating whether the tile wears the Fire Opal's face, whose letter takes its own ink.</summary>
    public bool IsOpal => ModifierId == FireOpalModifier.ModifierId;

    /// <summary>Gets a value indicating whether the tile wears the Pearl's face, whose letter takes its own ink.</summary>
    public bool IsPearl => ModifierId == PearlModifier.ModifierId;

    /// <summary>Gets a value indicating whether the tile is Ash, whose dark face takes a light letter.</summary>
    public bool IsAsh => ModifierId == AshModifier.ModifierId;

    /// <summary>
    /// Gets the hazard skin drawn over the tile's face and under its letter (<see cref="ArcadeTileArt.HazardSkin"/>: ice by its layers, vines), or
    /// <see langword="null"/>.
    /// </summary>
    public string? HazardSkin
    {
        get => _overSkin;
        private set => SetProperty(ref _overSkin, value);
    }

    /// <summary>Gets how <see cref="HazardSkin"/> plays.</summary>
    public SpriteClip? HazardSkinClip
    {
        get => _overSkinClip;
        private set => SetProperty(ref _overSkinClip, value);
    }

    /// <summary>Gets the badge drawn in the tile's corner (<see cref="ArcadeTileArt.Badge"/>), or <see langword="null"/>.</summary>
    public string? Badge
    {
        get => _badge;
        private set => SetProperty(ref _badge, value);
    }

    /// <summary>Gets how <see cref="Badge"/> plays.</summary>
    public SpriteClip? BadgeClip
    {
        get => _badgeClip;
        private set => SetProperty(ref _badgeClip, value);
    }

    /// <summary>Gets the box at the tile's top-right corner that <see cref="Badge"/> is drawn in.</summary>
    public BadgeBox? BadgeBox
    {
        get => _badgeBox;
        private set => SetProperty(ref _badgeBox, value);
    }

    /// <summary>Gets the tile's modifier id, or <see langword="null"/> for a plain tile.</summary>
    public string? ModifierId
    {
        get
        {
            return _modifierId;
        }

        private set
        {
            if (SetProperty(ref _modifierId, value))
            {
                OnPropertyChanged(nameof(SpokenName));
                OnPropertyChanged(nameof(IsOpal));
                OnPropertyChanged(nameof(IsPearl));
                OnPropertyChanged(nameof(IsAsh));
                OnPropertyChanged(nameof(RegionalIcon));
                OnPropertyChanged(nameof(IsTelevision));
                OnPropertyChanged(nameof(ShowMirror));
                OnPropertyChanged(nameof(Letter));
                OnPropertyChanged(nameof(IsLiveChannel));
            }
        }
    }

    /// <summary>Gets a value indicating whether this is a television.</summary>
    public bool IsTelevision => ModifierId == "retro-tv";

    /// <summary>Gets the moving aerial while the television holds a tuned channel.</summary>
    public string? Antenna => IsTelevision && _tuned ? "antenna_wiggle_loop" : null;

    /// <summary>Gets a value indicating whether a mirror currently reflects its letter.</summary>
    public bool ShowMirror => ModifierId == "mirror" && !IsSelected && !_inspected;

    /// <summary>Gets the live CRT channel readout.</summary>
    public string TelevisionReadout => $"CH {1 + (((Charges % 12) + 12) % 12):00}{(IsLiveChannel ? " · LIVE" : string.Empty)}{(_tuned ? " · tuned" : string.Empty)}";

    /// <summary>Gets a value indicating whether a TV is on its paying channel.</summary>
    public bool IsLiveChannel => ModifierId == "retro-tv" && Charges % 3 == 0;

    /// <summary>Gets the region-specific emblem for a campaign tile.</summary>
    public string? RegionalIcon => ModifierId switch
    {
        "retro-tv" => null,
        "blossom" => "extra_blossom",
        "mimic" => "extra_chest",
        { } id when AdventureTile.All.Any(tile => tile.Id == id) => "extra_" + id,
        { } id when CampaignTile.All.Any(tile => tile.Id == id) => "campaign_" + id.Replace('-', '_'),
        _ => null,
    };

    /// <summary>Gets the tile modifier's count: a frozen tile's layers left.</summary>
    public int Charges
    {
        get
        {
            return _charges;
        }

        private set
        {
            if (SetProperty(ref _charges, value))
            {
                OnPropertyChanged(nameof(IsLiveChannel));
                OnPropertyChanged(nameof(SpokenName));
            }
        }
    }

    /// <summary>Gets the name a screen reader says for the tile.</summary>
    public string SpokenName => string.Create(
        CultureInfo.InvariantCulture,
        $"{(IsWildcard && !IsRevealed ? "Wildcard" : Letter)}{Kind}{(IsTelevision ? ", " + TelevisionReadout : string.Empty)}{(Occupied ? ", occupied" : string.Empty)}{(VisitorMark ? ", creature target" : string.Empty)}{(Flame ? ", flame bonus" : string.Empty)}{(IsSubmerged ? ", under water" : string.Empty)}, row {Row + 1}, column {Column + 1}");

    // What a screen reader adds after the letter: the tile's kind, and a frozen tile's layers.
    private string Kind => ModifierId switch
    {
        GoldModifier.ModifierId => ", gold",
        ClockModifier.ModifierId => ", clock",
        CoinModifier.ModifierId => ", coin",
        GemModifier.ModifierId => ", gem",
        FrozenModifier.ModifierId => Charges == 1 ? ", frozen, 1 layer" : string.Create(CultureInfo.InvariantCulture, $", frozen, {Charges} layers"),
        VineModifier.ModifierId => ", overgrown",
        BombModifier.ModifierId => ", bomb",
        LavaModifier.ModifierId => ", lava",
        BurningModifier.ModifierId => ", burning",
        AshModifier.ModifierId => ", ash",
        LightningModifier.ModifierId => ", lightning",
        StunnedModifier.ModifierId => ", stunned",
        FireOpalModifier.ModifierId => ", fire opal",
        PearlModifier.ModifierId => ", pearl",
        SpinnerModifier.ModifierId => ", spinner",
        FadingModifier.ModifierId => IsFaded ? ", faded" : ", fading",
        LockedModifier.ModifierId => Charges > 0 ? ", locked" : ", unlocked",
        "retro-tv" when IsLiveChannel => ", retro TV, live channel",
        { } regional when RegionalIcon is not null => ", " + regional.Replace('-', ' '),
        _ => string.Empty,
    };

    /// <summary>
    /// Gets the text a die face shows: upper case, as the classic board shows it ("QU" for the two-letter face).
    /// </summary>
    /// <param name="face">The face.</param>
    /// <returns>The text.</returns>
    public static string TextOf(string face)
    {
        ArgumentNullException.ThrowIfNull(face);
        return face.ToUpperInvariant();
    }

    /// <summary>
    /// Gets a value indicating whether a square touches the tile's (eight neighbors).
    /// </summary>
    /// <param name="other">The other tile.</param>
    /// <returns><see langword="true"/> when adjacent.</returns>
    public bool IsAdjacentTo(ArcadeTileViewModel other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Position.IsAdjacentTo(other.Position);
    }

    /// <summary>Reveals a mirrored glyph while its tile has pointer or keyboard focus.</summary>
    /// <param name="inspected">Whether this tile is being examined.</param>
    public void Inspect(bool inspected)
    {
        if (_inspected != inspected)
        {
            _inspected = inspected;
            OnPropertyChanged(nameof(ShowMirror));
        }
    }

    /// <summary>
    /// Takes the tile's state from the board (after a fall, a Shake or a modifier's change).
    /// </summary>
    /// <param name="tile">The board's tile with this id.</param>
    /// <param name="position">Its square.</param>
    /// <param name="isSubmerged">Whether the flood's water covers its square.</param>
    /// <param name="blackout">Whether the current weather obscures letters.</param>
    /// <param name="visitor">Any visiting creature.</param>
    /// <param name="covered">Whether a creature currently occupies this space.</param>
    /// <param name="lantern">Whether a lantern reveals the stage.</param>
    /// <param name="occupiedByVisitor">Whether a creature specifically occupies this space.</param>
    public void Update(ArcadeTile tile, TilePosition position, bool isSubmerged = false, bool blackout = false, RoamingVisit? visitor = null, bool covered = false, bool lantern = false, bool occupiedByVisitor = false)
    {
        ArgumentNullException.ThrowIfNull(tile);
        Row = position.Row;
        Column = position.Column;
        Face = tile.Face;
        IsGold = tile.Has(GoldModifier.ModifierId);
        IsWildcard = tile.IsWildcard;
        IsSubmerged = isSubmerged;
        IsBlocked = !tile.IsSelectable || isSubmerged;
        VisitorMark = visitor?.Marks.Contains(position) == true;
        Occupied = occupiedByVisitor;
        Flame = visitor?.Burns(tile.Id) == true;
        bool shredded = visitor?.Shredded(tile.Id) == true;
        string? family = visitor?.Creature?.Family;
        bool dispelled = lantern || visitor?.RevealsLetters == true;
        if (_mirageDispelled != dispelled)
        {
            _mirageDispelled = dispelled;
            if (ModifierId == "mirage")
            {
                OnPropertyChanged(nameof(Letter));
                OnPropertyChanged(nameof(SpokenName));
            }
        }

        VisitorSkin = (Flame, shredded, occupiedByVisitor, family) switch
        {
            (true, _, _, _) => "dragon_burning_tile_loop",
            (_, true, _, _) => "panther_shredded_tile",
            (_, _, true, "mole") => "mole_hole_tile",
            _ => null,
        };

        // Anything that hides letters loses to a lantern, or to a visitor that shows them.
        bool swarmed = family == "bats" && VisitorMark;
        bool faded = tile.Has(FadingModifier.ModifierId) && FadingModifier.HasFaded(tile.ModifierState, Tuning);
        bool hiddenByWorld = tile.Modifier is CampaignTile regional && regional.HidesFace(tile.ModifierState);
        IsFaded = !_mirageDispelled && (blackout || swarmed || faded || hiddenByWorld || tile.Has("fog"));

        IsBlocked |= covered;
        string letter = IsWildcard || IsFaded ? WildcardText : TextOf(tile.Face);

        // A tile the Mole King stole from shows its hole, no letter, until the letter comes back.
        Letter = covered || tile.Has(HoleModifier.ModifierId) ? string.Empty : letter;
        ModifierId = tile.Modifier?.Id;
        Charges = tile.ModifierState.Charges;
        bool tuned = tile.ModifierState.ChannelHold > TimeSpan.Zero;
        if (_tuned != tuned)
        {
            _tuned = tuned;
            OnPropertyChanged(nameof(Antenna));
            OnPropertyChanged(nameof(TelevisionReadout));
        }

        IsFuseShort = tile.Has(BombModifier.ModifierId) && BombModifier.IsFuseShort(tile.ModifierState, Tuning);
        (string Sheet, SpriteClip Clip)? over = ArcadeTileArt.HazardSkin(tile, Tuning);
        HazardSkin = over?.Sheet;
        HazardSkinClip = over?.Clip;
        (string Sheet, SpriteClip Clip, BadgeBox Box)? badge = ArcadeTileArt.Badge(tile);
        Badge = badge?.Sheet;
        BadgeClip = badge?.Clip;
        BadgeBox = badge?.Box;
    }

    /// <summary>
    /// Marks the tile as burst: it pops where it is and then leaves; a wildcard first shows the letter its word gave it.
    /// </summary>
    /// <param name="revealedLetter">The letter a used wildcard became, or <see langword="null"/>.</param>
    public void Burst(char? revealedLetter)
    {
        IsSelected = false;
        IsHinted = false;
        if (revealedLetter is { } letter && IsWildcard)
        {
            Letter = char.ToUpperInvariant(letter).ToString(CultureInfo.InvariantCulture);
            IsRevealed = true;
        }

        IsBursting = true;
    }
}
