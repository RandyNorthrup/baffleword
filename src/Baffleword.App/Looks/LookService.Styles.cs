// <copyright file="LookService.Styles.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Baffleword.Core.Arcade;
using Microsoft.Extensions.Logging;

/// <content>Earned dice and trails persist separately from the selected scenery.</content>
public sealed partial class LookService
{
    private readonly IArcadeRelicStore? _styleRelics;
    private readonly SemaphoreSlim _styleWrites = new(1);
    private int _pendingStyleWrites;
    private RelicInventory? _inventory;
    private string? _chosenTiles;
    private string? _chosenTrail;

    /// <summary>Gets the equipped style for either set of choices.</summary>
    /// <param name="trail">Read the trail or dice setting.</param>
    /// <returns>The chosen reward, or the world default.</returns>
    public ArcadeCosmetic EquippedStyle(bool trail)
    {
        string? id = trail ? _chosenTrail : _chosenTiles;
        return ArcadeCosmetic.All.FirstOrDefault(style => style.IsTrail == trail && style.Id == id && IsEarned(style)) ??
            ArcadeCosmetic.All.First(style => style.IsTrail == trail && style.WorldId is null);
    }

    /// <summary>Checks the current save's entitlement.</summary>
    /// <param name="style">Style to check.</param>
    /// <returns>Whether the style can be equipped.</returns>
    public bool IsEarned(ArcadeCosmetic style)
    {
        ArgumentNullException.ThrowIfNull(style);
        if (style.Relic is not null)
        {
            return _inventory?.Owned.Contains(style.Id) == true;
        }

        if (style.WorldId is null)
        {
            return true;
        }

        string look = ArcadeCatalog.Default.GetWorld(style.WorldId).LookId;
        return style.IsMastery ? _worlds.HasMastered(look) : _worlds.HasReached(look) || _worlds.PlayerLevel >= style.UnlockLevel;
    }

    /// <summary>Gets the available quantity of a creature keepsake.</summary>
    /// <param name="name">Keepsake name.</param>
    /// <returns>Unspent quantity.</returns>
    public int RelicCount(string name) => _inventory?.Available.GetValueOrDefault(name) ?? 0;

    /// <summary>Reads current keepsakes before the wardrobe is opened.</summary>
    /// <returns>The read.</returns>
    public async Task RefreshRelicsAsync()
    {
        if (_styleRelics is not null)
        {
            _inventory = await _styleRelics.InventoryAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Gets the source look for inspecting a style in the wardrobe.</summary>
    /// <param name="style">The selected sample.</param>
    /// <returns>The shipped art definition.</returns>
    public LookDefinition? SampleLook(ArcadeCosmetic style)
    {
        ArgumentNullException.ThrowIfNull(style);
        string lookId = ArcadeCatalog.Default.GetWorld(style.WorldId ?? "meadow").LookId;
        return Catalog?.TryGet(lookId, out LookDefinition? look) == true ? look : null;
    }

    /// <summary>Loads a tile sample. The wardrobe owns and releases its preview.</summary>
    /// <param name="look">Source artwork.</param>
    /// <param name="theme">Current theme.</param>
    /// <returns>The frame using the same sizing and material as a playable die.</returns>
    /// <param name="mastery">Use the gold mastery artwork.</param>
    public FrameSkin SampleTile(LookDefinition look, LookVariant theme, bool mastery = false)
    {
        ArgumentNullException.ThrowIfNull(look);
        return LookAssets.LoadTileFrame(look, LookFrameSlot.TileNormal, theme, mastery, _loader);
    }

    /// <summary>Equips a permanent reward after its selection has reached the save.</summary>
    /// <param name="style">The requested finish.</param>
    /// <returns>Whether the selection succeeded.</returns>
    public async Task<bool> EquipStyleAsync(ArcadeCosmetic style)
    {
        ArgumentNullException.ThrowIfNull(style);
        ObjectDisposedException.ThrowIf(_disposed, this);
        _pendingStyleWrites++;
        await _styleWrites.WaitAsync().ConfigureAwait(true);
        try
        {
            if (!ArcadeCosmetic.All.Contains(style))
            {
                return false;
            }

            if (!IsEarned(style))
            {
                if (style.Relic is null || _styleRelics is null || !await _styleRelics.CraftAsync(style).ConfigureAwait(true))
                {
                    return false;
                }

                await RefreshRelicsAsync().ConfigureAwait(true);
            }

            await _settings.SetAsync(style.IsTrail ? "Style.Trail" : "Style.Tiles", style.Id).ConfigureAwait(true);
            if (_disposed)
            {
                return false;
            }

            if (style.IsTrail)
            {
                _chosenTrail = style.Id;
            }
            else
            {
                _chosenTiles = style.Id;
                _preloaded?.Dispose();
                _preloaded = null;
            }

            LookAssets? before = Active;
            if (Catalog is not null)
            {
                Apply(Resolve(Catalog, Context));
            }

            if (ReferenceEquals(before, Active))
            {
                LookChanged?.Invoke(this, EventArgs.Empty);
            }

            return true;
        }
        finally
        {
            _styleWrites.Release();
            if (--_pendingStyleWrites == 0 && _disposed)
            {
                _styleWrites.Dispose();
            }
        }
    }

    private async Task LoadStylesAsync()
    {
        try
        {
            _chosenTiles = await _settings.GetAsync("Style.Tiles").ConfigureAwait(true);
            _chosenTrail = await _settings.GetAsync("Style.Trail").ConfigureAwait(true);
            await RefreshRelicsAsync().ConfigureAwait(true);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _logger.LogWarning(error, "Could not read the saved board styles");
        }
    }

    private bool MasteryFor(LookDefinition look) => !IsMenuLook(look) && EquippedStyle(false).IsMastery;

    private LookDefinition? TileLookFor(LookDefinition look) =>
        !IsMenuLook(look) && EquippedStyle(false) is { WorldId: not null } style ? SampleLook(style) : null;
}
