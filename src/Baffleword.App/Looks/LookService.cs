// <copyright file="LookService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia.Media;
using Baffleword.App.Services;
using Baffleword.Core.Repositories;
using Microsoft.Extensions.Logging;

/// <summary>
/// The game's <see cref="ILookService"/>: resolves the look from the context, loads its pictures, swaps its resource
/// dictionary into the target and frees the previous look's pictures. Scape choices are stored under
/// <c>Scape.Tournament</c>, <c>Scape.Casual</c> and <c>Scape.Daily</c>; the seasons are read on the player's local date
/// through the game's clock, and the Casual world scapes follow the Arcade's progress. UI thread only.
/// </summary>
public sealed partial class LookService : ILookService, IDisposable
{
    /// <summary>The prefix of the settings keys that store the scape choices.</summary>
    public const string ScapeSettingPrefix = "Scape.";

    private readonly ISettingsRepository _settings;
    private readonly ILookAssetLoader _loader;
    private readonly ILookResourceTarget _target;
    private readonly IWorldProgress _worlds;
    private readonly TimeProvider _time;
    private readonly ILogger<LookService> _logger;
    private readonly Func<LookCatalog> _catalog;
    private readonly Dictionary<ScapeFamily, string> _choices = [];
    private LookAssets? _active;

    // The menu look's assets, kept while a round shows so the menus come back without loading them again.
    private LookAssets? _menu;

    // A look loaded ahead of its screen (a Play card's round), taken by the Show that needs it.
    private LookAssets? _preloaded;
    private LookDefinition? _roundScape;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LookService"/> class that reads the shipped looks.
    /// </summary>
    /// <param name="settings">The settings that keep the scape choices.</param>
    /// <param name="loader">Loads the looks' pictures.</param>
    /// <param name="target">Receives the showing look's resource dictionary.</param>
    /// <param name="worlds">The Arcade worlds the player has reached, whose scenes the Casual scapes offer.</param>
    /// <param name="time">The game's clock, whose local date decides the seasons.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="relics">The owned creature-crafted styles.</param>
    public LookService(ISettingsRepository settings, ILookAssetLoader loader, ILookResourceTarget target, IWorldProgress worlds, TimeProvider time, ILogger<LookService> logger, Core.Arcade.IArcadeRelicStore? relics = null)
        : this(settings, loader, target, worlds, time, logger, () => new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder), relics)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LookService"/> class.
    /// </summary>
    /// <param name="settings">The settings that keep the scape choices.</param>
    /// <param name="loader">Loads the looks' pictures.</param>
    /// <param name="target">Receives the showing look's resource dictionary.</param>
    /// <param name="worlds">The Arcade worlds the player has reached, whose scenes the Casual scapes offer.</param>
    /// <param name="time">The game's clock, whose local date decides the seasons.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="catalog">Reads the catalog; it may throw <see cref="LookCatalogException"/>.</param>
    /// <param name="relics">The owned creature-crafted styles.</param>
    public LookService(ISettingsRepository settings, ILookAssetLoader loader, ILookResourceTarget target, IWorldProgress worlds, TimeProvider time, ILogger<LookService> logger, Func<LookCatalog> catalog, Core.Arcade.IArcadeRelicStore? relics = null)
    {
        _styleRelics = relics;
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _loader = loader ?? throw new ArgumentNullException(nameof(loader));
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _worlds = worlds ?? throw new ArgumentNullException(nameof(worlds));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _worlds.Changed += OnWorldsChanged;
    }

    /// <inheritdoc/>
    public event EventHandler? LookChanged;

    /// <inheritdoc/>
    public event EventHandler? ScapesChanged;

    /// <inheritdoc/>
    public LookCatalog? Catalog { get; private set; }

    /// <inheritdoc/>
    public LookDefinition? Current => _active?.Look;

    /// <inheritdoc/>
    public LookContext Context { get; private set; } = LookContext.Menus;

    /// <summary>Gets the showing look's assets, for tests of the swap.</summary>
    public LookAssets? Active => _active;

    /// <summary>
    /// Gets the settings key of a family's scape choice.
    /// </summary>
    /// <param name="family">The scape family.</param>
    /// <returns>The key, for example <c>Scape.Casual</c>.</returns>
    public static string SettingKey(ScapeFamily family) => ScapeSettingPrefix + LookNames.Of(family);

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A stored choice that cannot be read must never stop start-up; the family keeps its default scape.")]
    public async Task LoadAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        try
        {
            Catalog = _catalog();
        }
        catch (LookCatalogException ex)
        {
            _logger.LogError(ex, "The shipped looks are broken; the screens keep the plain palette");
            Catalog = null;
            return;
        }

        foreach (ScapeFamily family in ScapeFamilies.All)
        {
            string? stored = null;
            try
            {
                stored = await _settings.GetAsync(SettingKey(family)).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogError(ex, "Could not read the {Family} scape choice; using the default", family);
            }

            if (stored is null)
            {
                continue;
            }

            // A seasonal scape or a world not reached yet is kept for when the family can pick it: the progress is read
            // after the looks, and the season comes round again. Only a choice the family can never pick is dropped.
            if (CanEverPick(family, stored))
            {
                _choices[family] = stored;
            }
            else
            {
                _logger.LogWarning("Ignoring the stored scape {Scape} for {Family} rounds, which cannot pick it; using the default", stored, family);
            }
        }

        await LoadStylesAsync().ConfigureAwait(true);
        Show(Context);
    }

    /// <inheritdoc/>
    public void Show(LookContext context)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // A round's scape is settled when the style's rounds start: its results and Play Again keep it.
        bool sameRound = context.Kind == LookContextKind.Round && context == Context && _roundScape is not null;
        Context = context;
        if (Catalog is null)
        {
            return;
        }

        if (context.Kind == LookContextKind.Round && !sameRound)
        {
            _roundScape = SettleRoundScape(Catalog, context.Family);
        }

        Apply(Resolve(Catalog, context));
    }

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A pre-load is only a head start: a look whose pictures fail to load is loaded, or kept, when shown, and the error is logged.")]
    public void Preload(LookContext context)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Catalog is null)
        {
            return;
        }

        LookDefinition look = context.Kind == LookContextKind.Round && !(context == Context && _roundScape is not null)
            ? SettleRoundScape(Catalog, context.Family)
            : Resolve(Catalog, context);
        if (ReferenceEquals(_active?.Look, look) || ReferenceEquals(_menu?.Look, look) || ReferenceEquals(_preloaded?.Look, look))
        {
            return;
        }

        _preloaded?.Dispose();
        _preloaded = null;
        try
        {
            _preloaded = LookAssets.Load(look, _loader, TileLookFor(look), MasteryFor(look));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Could not pre-load the {Look} look", look.Id);
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<LookDefinition> ScapesFor(ScapeFamily family) => Catalog is null ? [] : Offered(Catalog, family, Today());

    /// <inheritdoc/>
    public LookDefinition? ScapeFor(ScapeFamily family) => Catalog is null ? null : Showing(Catalog, family, Today());

    /// <inheritdoc/>
    public async Task ChooseScapeAsync(ScapeFamily family, string lookId)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(lookId);
        if (!ScapesFor(family).Any(look => string.Equals(look.Id, lookId, StringComparison.Ordinal)))
        {
            throw new ArgumentException($"'{lookId}' is not a scape {LookNames.Of(family)} rounds can pick today.", nameof(lookId));
        }

        _choices[family] = lookId;
        if (Catalog is not null && Context.Kind == LookContextKind.Round && Context.Family == family)
        {
            _roundScape = SettleRoundScape(Catalog, family);
            Apply(_roundScape);
        }

        await _settings.SetAsync(SettingKey(family), lookId).ConfigureAwait(true);
    }

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A thumbnail that cannot be read must never stop the picker; its card shows without a picture and the error is logged.")]
    public IImage? LoadThumbnail(LookDefinition look)
    {
        ArgumentNullException.ThrowIfNull(look);
        try
        {
            return _loader.LoadThumbnail(look);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Could not load the {Look} thumbnail; its card shows without a picture", look.Id);
            return null;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_pendingStyleWrites == 0)
        {
            _styleWrites.Dispose();
        }

        _worlds.Changed -= OnWorldsChanged;
        _active?.Dispose();
        if (!ReferenceEquals(_menu, _active))
        {
            _menu?.Dispose();
        }

        _preloaded?.Dispose();
        _active = null;
        _menu = null;
        _preloaded = null;
    }

    /// <summary>
    /// Shows a look by its id whatever the context, so the look gates can render every look's screens, a seasonal
    /// scape out of its season included. The context stays as it was.
    /// </summary>
    /// <param name="lookId">The look.</param>
    /// <exception cref="ArgumentException">The catalog has no such look.</exception>
    internal void ShowLook(string lookId)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Catalog is null || !Catalog.TryGet(lookId, out LookDefinition? look))
        {
            throw new ArgumentException($"The catalog has no look '{lookId}'.", nameof(lookId));
        }

        Apply(look);
    }

    private LookDefinition Resolve(LookCatalog catalog, LookContext context)
    {
        switch (context.Kind)
        {
            case LookContextKind.Round:
                return _roundScape ?? catalog.MenuLook;
            case LookContextKind.ArcadeWorld when context.WorldId is { } world:
                if (catalog.TryGet(world, out LookDefinition? look) && look.Kind == LookKind.World)
                {
                    return look;
                }

                _logger.LogWarning("The Arcade world {World} has no look; showing the menu look", world);
                return catalog.MenuLook;
            default:
                return catalog.MenuLook;
        }
    }

    // The player's local date, which decides the seasons.
    private DateOnly Today() => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    // The scapes a family is offered on a date: the year-round ones, then the seasonal ones offered that day (Casual
    // only), then the look of every world reached, in world order (Casual only; a look the Arcade has no world for is
    // never offered).
    private List<LookDefinition> Offered(LookCatalog catalog, ScapeFamily family, DateOnly today)
    {
        bool seasons = ScapeFamilies.TakesSeasons(family);
        List<LookDefinition> offered = [.. catalog.ScapesFor(family).Where(look => look.Season is not { } season || (seasons && SeasonalCalendar.IsOffered(season, today)))];
        if (ScapeFamilies.TakesWorlds(family))
        {
            foreach (string world in _worlds.Worlds.Where(_worlds.HasReached))
            {
                if (catalog.TryGet(world, out LookDefinition? look) && look.Kind == LookKind.World)
                {
                    offered.Add(look);
                }
            }
        }

        return offered;
    }

    // The scape a family's rounds show on a date: the player's choice while it is offered, otherwise the seasonal scape
    // in season (Casual), otherwise the family's default.
    private LookDefinition Showing(LookCatalog catalog, ScapeFamily family, DateOnly today)
    {
        if (_choices.TryGetValue(family, out string? id) && Offered(catalog, family, today).Find(look => string.Equals(look.Id, id, StringComparison.Ordinal)) is { } chosen)
        {
            return chosen;
        }

        LookDefinition? inSeason = ScapeFamilies.TakesSeasons(family)
            ? catalog.ScapesFor(family).FirstOrDefault(look => look.Season is { } season && SeasonalCalendar.IsInSeason(season, today))
            : null;
        return inSeason ?? catalog.DefaultScape(family);
    }

    // The scape a round of the family starts in, with a note when the player's choice isn't offered that day.
    private LookDefinition SettleRoundScape(LookCatalog catalog, ScapeFamily family)
    {
        LookDefinition scape = Showing(catalog, family, Today());
        if (_choices.TryGetValue(family, out string? id) && !string.Equals(id, scape.Id, StringComparison.Ordinal) && _logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("The {Family} scape choice {Scape} isn't offered today; showing {Shown}", family, id, scape.Id);
        }

        return scape;
    }

    // Whether a stored choice is one the family can pick at some time: a year-round scape, a seasonal one (Casual), or
    // the look of a world the Arcade has (Casual), reached or not.
    private bool CanEverPick(ScapeFamily family, string lookId)
    {
        if (Catalog is null || !Catalog.TryGet(lookId, out LookDefinition? look))
        {
            return false;
        }

        return look.Season is null
            ? LookCatalog.IsScapeFor(family, look) || (ScapeFamilies.TakesWorlds(family) && look.Kind == LookKind.World && _worlds.Worlds.Contains(lookId, StringComparer.Ordinal))
            : LookCatalog.IsScapeFor(family, look) && ScapeFamilies.TakesSeasons(family);
    }

    private void OnWorldsChanged(object? sender, EventArgs e) => ScapesChanged?.Invoke(this, EventArgs.Empty);

    // The look's assets when already loaded: the menu look's kept ones, or a pre-load.
    private LookAssets? Take(LookDefinition look)
    {
        if (_menu is not null && ReferenceEquals(_menu.Look, look))
        {
            return _menu;
        }

        if (_preloaded is not null && ReferenceEquals(_preloaded.Look, look) && ReferenceEquals(_preloaded.TileLook, TileLookFor(look)) && _preloaded.Mastery == MasteryFor(look))
        {
            LookAssets taken = _preloaded;
            _preloaded = null;
            return taken;
        }

        return null;
    }

    private bool IsMenuLook(LookDefinition look) => Catalog is not null && ReferenceEquals(look, Resolve(Catalog, LookContext.Menus));

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A look whose pictures fail to load must never stop the game; the previous look stays and the error is logged.")]
    private void Apply(LookDefinition look)
    {
        LookDefinition? tileLook = TileLookFor(look);
        if (_active is not null && ReferenceEquals(_active.Look, look) && ReferenceEquals(_active.TileLook, tileLook) && _active.Mastery == MasteryFor(look))
        {
            return;
        }

        LookAssets? loaded = null;
        try
        {
            LookAssets? next = Take(look);
            if (next is null)
            {
                loaded = LookAssets.Load(look, _loader, tileLook, MasteryFor(look));
                next = loaded;
            }

            LookAssets? previous = _active;
            _target.Swap(previous?.Resources, next.Resources);
            _active = next;
            loaded = null;

            // Every screen now binds to the new dictionary; the old pictures can go, unless they are the menu look's,
            // which stay for the menus to come back to.
            if (previous is not null && IsMenuLook(previous.Look))
            {
                _menu = previous;
            }
            else if (previous is not null && !ReferenceEquals(previous, _menu))
            {
                previous.Dispose();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Could not load the {Look} look; keeping the current one", look.Id);
            return;
        }
        finally
        {
            loaded?.Dispose();
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Look set to {Look}", look.Id);
        }

        LookChanged?.Invoke(this, EventArgs.Empty);
    }
}
