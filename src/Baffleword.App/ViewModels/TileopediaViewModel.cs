// <copyright file="TileopediaViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Windows.Input;
using Baffleword.App.Navigation;
using Baffleword.Core.Arcade;
using Microsoft.Data.Sqlite;

/// <summary>A browsable field guide to every playable tile, weather event and boss.</summary>
public sealed partial class TileopediaViewModel : ViewModelBase, IEscapeHandler, IDisposable
{
    private readonly HashSet<string> _bosses = [.. ArcadeCatalog.Default.Worlds.Select(w => w.Levels[^1].Boss!.Id)];
    private readonly IIntroCardStore _store;
    private readonly IArcadeRelicStore? _relicStore;
    private IReadOnlyDictionary<string, int> _keepsakes = new Dictionary<string, int>(StringComparer.Ordinal);
    private IReadOnlySet<string> _discovered = new HashSet<string>(StringComparer.Ordinal);
    private string? _worldPrefix;
    private int _group;
    private IntroCard? _selected;
    private string _filter = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="TileopediaViewModel"/> class.</summary>
    /// <param name="store">Local discoveries.</param>
    /// <param name="navigation">Return to the previous screen.</param>
    /// <param name="relicStore">Saved creature keepsakes.</param>
    /// <param name="sprites">The shared library for animated guide pages.</param>
    /// <param name="motion">The player's motion preference.</param>
    public TileopediaViewModel(IIntroCardStore store, INavigationService navigation, IArcadeRelicStore? relicStore = null, Baffleword.Fx.Engine.SpriteLibrary? sprites = null, Services.IEffectsSettings? motion = null)
    {
        _store = store;
        _relicStore = relicStore;
        _previewSprites = sprites;
        _previewPacks = new Effects.SpritePackSlot(sprites);
        _motion = motion;
        _previewClock.Tick += NextPreview;
        StepPreviewCommand = new RelayCommand(() => NextPreview(this, EventArgs.Empty));
        ArgumentNullException.ThrowIfNull(navigation);
        BackCommand = new RelayCommand(() =>
        {
            if (!navigation.GoBack())
            {
                navigation.NavigateTo<ArcadeHubViewModel>();
            }
        });
        Show(0);
        _ = ReadDiscoveriesAsync();
    }

    /// <summary>Gets the type filters.</summary>
    public static IReadOnlyList<string> Groups { get; } = ["Tiles", "Weather", "Bosses", "Spells", "Board Goals", "Creatures"];

    /// <summary>Gets the current book title.</summary>
    public string Title => IsSpellbook ? "Spellbook" : "Tileopedia";

    /// <summary>Gets a value indicating whether this book contains one world's spell discoveries.</summary>
    public bool IsSpellbook => _worldPrefix is not null;

    /// <summary>Gets the world shown by the spellbook.</summary>
    public string WorldName { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether the selected page is a puzzle in this world's spellbook.</summary>
    public bool IsHiddenSpell => IsSpellbook && Selected is { } card && !_discovered.Contains(_worldPrefix + card.Id);

    /// <summary>Gets the search prompt appropriate to this book.</summary>
    public string SearchPrompt => IsSpellbook ? "Find a spell or clue…" : "Find an entry…";

    /// <summary>Gets the return command.</summary>
    public ICommand BackCommand { get; }

    /// <summary>Gets or sets the category shown.</summary>
    public int Group { get => _group; set => Show(value); }

    /// <summary>Gets or sets the name filter.</summary>
    public string Filter
    {
        get
        {
            return _filter;
        }

        set
        {
            if (SetProperty(ref _filter, value ?? string.Empty))
            {
                Show(Group);
            }
        }
    }

    /// <summary>Gets the pages in this index.</summary>
    public IReadOnlyList<IntroCard> Pages { get; private set; } = [];

    /// <summary>Gets or sets the page being read.</summary>
    public IntroCard? Selected
    {
        get
        {
            return _selected;
        }

        set
        {
            if (SetProperty(ref _selected, value))
            {
                OnPropertyChanged(nameof(Icon));
                OnPropertyChanged(nameof(Discovery));
                OnPropertyChanged(nameof(IsHiddenSpell));
                OnPropertyChanged(nameof(Keepsake));
                ResetPreview();
            }
        }
    }

    /// <summary>Gets the icon for the selected entry.</summary>
    public string? Icon => Selected?.Preview switch
    {
        null => null,
        _ when WeatherKinds.TryParse(Selected.Id, out WeatherKind weather) => Effects.ArcadeTileArt.Icon(weather),
        "tile:spinner" => "campaign_gear",
        "tile:fading" => "campaign_pixel",
        string preview when preview.StartsWith("icon:", StringComparison.Ordinal) => preview[5..],
        _ => "journal_" + Selected.Id.Replace('-', '_'),
    };

    /// <summary>Gets the selected entry's discovery status.</summary>
    public string Discovery => _selected is not null && _discovered.Contains(_worldPrefix + _selected.Id) ? "Discovered" : "Still to discover";

    /// <summary>Gets the player's collected quantity of this creature's keepsake.</summary>
    public string Keepsake => _selected is { } card && card.Id.StartsWith("visit-", StringComparison.Ordinal) && RoamingCreature.Find(card.Id[6..])?.Relic is { } name
        ? $"{name} · {_keepsakes.GetValueOrDefault(name)} collected"
        : string.Empty;

    /// <summary>Gets the number of discovered pages.</summary>
    public string Progress { get; private set; } = string.Empty;

    /// <inheritdoc/>
    public bool HandleEscape() => IEscapeHandler.Run(BackCommand);

    /// <summary>Shows the discoveries from one world's stages.</summary>
    /// <param name="id">World identifier.</param>
    /// <param name="name">World display name.</param>
    public void OpenSpellbook(string id, string name)
    {
        _worldPrefix = $"world/{id}/";
        WorldName = name;
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsSpellbook));
        OnPropertyChanged(nameof(SearchPrompt));
        OnPropertyChanged(nameof(WorldName));
        Show(3);
    }

    private async Task ReadDiscoveriesAsync()
    {
        try
        {
            _discovered = await _store.LoadDiscoveriesAsync().ConfigureAwait(true);
            if (_relicStore is not null)
            {
                _keepsakes = await _relicStore.ReadAsync().ConfigureAwait(true);
                OnPropertyChanged(nameof(Keepsake));
            }

            int count = IntroCardCatalog.Default.Cards.Count(card => _discovered.Contains(card.Id));
            Progress = $"{count} of {IntroCardCatalog.Default.Cards.Count} discovered";
            if (IsSpellbook)
            {
                Show(3);
            }

            OnPropertyChanged(nameof(Discovery));
        }
        catch (SqliteException)
        {
            Progress = "Discovery history unavailable";
        }

        OnPropertyChanged(nameof(Progress));
    }

    private void Show(int group)
    {
        if (group < 0 || group >= Groups.Count)
        {
            return;
        }

        _group = group;
        IntroCard[] cards = [.. IntroCardCatalog.Default.Cards.Where(card => Category(card) == group)];
        var ordered = cards.OrderBy(card => card.Name, StringComparer.OrdinalIgnoreCase);
        if (IsSpellbook)
        {
            int total = cards.Length;
            bool Known(IntroCard card) => _discovered.Contains(_worldPrefix + card.Id);
            int known = cards.Count(Known);
            ordered = cards.Select(card => Known(card) ? card : Hide(card)).OrderByDescending(Known).ThenBy(card => card.Name, StringComparer.OrdinalIgnoreCase);
            Progress = $"{known} of {total} discovered";
            OnPropertyChanged(nameof(Progress));
        }

        Pages = [.. ordered.Where(card => card.Name.Contains(Filter, StringComparison.OrdinalIgnoreCase))];
        IntroCard? next = Pages.Count == 0 ? null : Pages.FirstOrDefault(card => card.Id == Selected?.Id) ?? Pages[0];
        OnPropertyChanged(nameof(Group));
        OnPropertyChanged(nameof(Pages));
        Selected = next;
    }

    private IntroCard Hide(IntroCard card) => card with
    {
        Name = card.Clue ?? "Hidden Spell",
        Does = $"Trace the {card.Name.Length}-letter answer on the board in {WorldName}. The spell casts as soon as you finish the word.",
        Tip = string.Empty,
    };

    private int Category(IntroCard card) => card.Id switch
    {
        string id when id.StartsWith("spell-", StringComparison.Ordinal) => 3,
        "golden-word" or "light-board" => 4,
        string id when id.StartsWith("visit-", StringComparison.Ordinal) => 5,
        string id when _bosses.Contains(id) => 2,
        _ => WeatherKinds.TryParse(card.Id, out _) ? 1 : 0,
    };
}
