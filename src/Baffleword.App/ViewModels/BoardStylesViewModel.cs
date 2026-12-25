// <copyright file="BoardStylesViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Baffleword.App.Effects;
using Baffleword.App.Looks;
using Baffleword.App.Navigation;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Engine;
using Microsoft.Data.Sqlite;
using SkiaSharp;

/// <summary>Previews, earns and equips dice finishes and tracing effects for the local player.</summary>
public sealed class BoardStylesViewModel : ViewModelBase, IEscapeHandler, IDisposable, IFlushesOnExit
{
    private readonly LookService _looks;
    private readonly Dictionary<string, IImage?> _thumbnails = [];
    private BoardStyleChoice? _selected;
    private bool _busy;
    private Task _equipWork = Task.CompletedTask;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="BoardStylesViewModel"/> class.</summary>
    /// <param name="looks">Campaign entitlement and board artwork.</param>
    /// <param name="navigation">The screen the player came from.</param>
    public BoardStylesViewModel(LookService looks, INavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        _looks = looks;
        TilesCommand = new RelayCommand(() => ChooseSet(false));
        TrailsCommand = new RelayCommand(() => ChooseSet(true));
        EquipCommand = new RelayCommand(() => _equipWork = EquipAsync(), () => CanEquip);
        BackCommand = new RelayCommand(() =>
        {
            if (!navigation.GoBack())
            {
                navigation.NavigateTo<ArcadeHubViewModel>();
            }
        });
        _looks.ScapesChanged += OnProgress;
        Reload();
        Initialization = ReadRelicsAsync();
    }

    /// <summary>Gets the current relic balance read.</summary>
    public Task Initialization { get; }

    /// <summary>Gets the Dice tab.</summary>
    public RelayCommand TilesCommand { get; }

    /// <summary>Gets the Trails tab.</summary>
    public RelayCommand TrailsCommand { get; }

    /// <summary>Gets the action to wear the preview.</summary>
    public RelayCommand EquipCommand { get; }

    /// <summary>Gets the return action.</summary>
    public RelayCommand BackCommand { get; }

    /// <summary>Gets a value indicating whether the trail collection is open.</summary>
    public bool Trails { get; private set; }

    /// <summary>Gets the visible styles.</summary>
    public IReadOnlyList<BoardStyleChoice> Choices { get; private set; } = [];

    /// <summary>Gets or sets the live preview.</summary>
    public BoardStyleChoice? Selected
    {
        get
        {
            return _selected;
        }

        set
        {
            if (SetProperty(ref _selected, value))
            {
                LoadPreview();
            }
        }
    }

    /// <summary>Gets the dice artwork.</summary>
    public FrameSkin? TileSample { get; private set; }

    /// <summary>Gets the letter ink paired with that finish.</summary>
    public IBrush? Ink { get; private set; }

    /// <summary>Gets the actual trace material.</summary>
    public Bitmap? TrailImage { get; private set; }

    /// <summary>Gets the number of earned items.</summary>
    public string Collection { get; private set; } = string.Empty;

    /// <summary>Gets how the player earns this choice.</summary>
    public string Requirement => Selected?.Style switch
    {
        { Relic: { } relic } style when _looks.IsEarned(style) => $"Crafted with {style.Cost} × {relic}.",
        { IsMastery: true, WorldId: { } id } style when _looks.IsEarned(style) => $"All 33 stars earned in {ArcadeCatalog.Default.GetWorld(id).Name}.",
        { WorldId: { } id } style when _looks.IsEarned(style) => $"A finish from {ArcadeCatalog.Default.GetWorld(id).Name}.",
        { Relic: { } relic } style => $"Craft with {style.Cost} × {relic}. You have {_looks.RelicCount(relic)}.",
        { IsMastery: true, WorldId: { } id } => $"Earn every star in {ArcadeCatalog.Default.GetWorld(id).Name}.",
        { WorldId: { } id } style => $"Unlock in {ArcadeCatalog.Default.GetWorld(id).Name} or at player level {style.UnlockLevel}.",
        _ => "Follows the scenery of the board you play.",
    };

    /// <summary>Gets the action label.</summary>
    public string EquipLabel
    {
        get
        {
            if (Selected is not { } item)
            {
                return "Equip";
            }

            if (_looks.EquippedStyle(Trails) == item.Style)
            {
                return "Equipped";
            }

            if (item.Style.Relic is { } relic && !_looks.IsEarned(item.Style))
            {
                return _looks.RelicCount(relic) >= item.Style.Cost ? "Craft and Equip" : "Locked";
            }

            return _looks.IsEarned(item.Style) ? "Equip" : "Locked";
        }
    }

    /// <summary>Gets a value indicating whether the current choice can be equipped.</summary>
    public bool CanEquip => !_busy && Selected is { } item && (_looks.IsEarned(item.Style) || (item.Style.Relic is { } relic && _looks.RelicCount(relic) >= item.Style.Cost)) && item.Style != _looks.EquippedStyle(Trails);

    /// <summary>Gets status feedback for assistive technologies.</summary>
    public string Feedback { get; private set; } = string.Empty;

    /// <inheritdoc/>
    public bool HandleEscape() => IEscapeHandler.Run(BackCommand);

    /// <inheritdoc/>
    public Task FlushForExitAsync() => _equipWork;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _looks.ScapesChanged -= OnProgress;
        TileSample?.Dispose();
        TrailImage?.Dispose();
        foreach (IDisposable image in _thumbnails.Values.OfType<IDisposable>())
        {
            image.Dispose();
        }
    }

    private async Task ReadRelicsAsync()
    {
        try
        {
            await _looks.RefreshRelicsAsync().ConfigureAwait(true);
            if (!_disposed)
            {
                Reload(Selected?.Style.Id);
            }
        }
        catch (SqliteException)
        {
            Feedback = "Creature keepsakes could not be read.";
            OnPropertyChanged(nameof(Feedback));
        }
    }

    private void ChooseSet(bool trails)
    {
        if (Trails != trails && !_busy)
        {
            Trails = trails;
            Feedback = string.Empty;
            OnPropertyChanged(nameof(Trails));
            Reload();
        }
    }

    private void OnProgress(object? sender, EventArgs args) => Reload(Selected?.Style.Id);

    private void Reload(string? chosen = null)
    {
        var choices = new List<BoardStyleChoice>();
        ArcadeCosmetic equipped = _looks.EquippedStyle(Trails);
        foreach (ArcadeCosmetic style in ArcadeCosmetic.All.Where(option => option.IsTrail == Trails))
        {
            ArcadeWorld? world = style.WorldId is null ? null : ArcadeCatalog.Default.GetWorld(style.WorldId);
            string status = style == equipped ? "Equipped" : "Available";
            if (style.Relic is { } relic && !_looks.IsEarned(style))
            {
                status = $"{relic} · {_looks.RelicCount(relic)} of {style.Cost} needed";
            }
            else if (!_looks.IsEarned(style) && world is not null)
            {
                status = style.IsMastery ? $"Earn all {world.MaximumStars} stars in {world.Name}" : $"Reach {world.Name} or player level {style.UnlockLevel}";
            }

            LookDefinition? look = _looks.SampleLook(style);
            if (look is not null && !_thumbnails.ContainsKey(look.Id))
            {
                _thumbnails.Add(look.Id, _looks.LoadThumbnail(look));
            }

            choices.Add(new BoardStyleChoice(style, status, look is null ? null : _thumbnails[look.Id]));
        }

        Choices = choices;
        int total = ArcadeCosmetic.All.Count(style => style.WorldId is not null);
        int earned = ArcadeCosmetic.All.Count(style => style.WorldId is not null && _looks.IsEarned(style));
        Collection = $"{earned} of {total} earned";
        OnPropertyChanged(nameof(Choices));
        OnPropertyChanged(nameof(Collection));
        Selected = choices.FirstOrDefault(item => item.Style.Id == chosen) ?? choices.Single(item => item.Style == equipped);
    }

    private void LoadPreview()
    {
        FrameSkin? previousSkin = TileSample;
        Bitmap? previousTrail = TrailImage;
        TileSample = null;
        TrailImage = null;
        if (Selected is { } item && _looks.SampleLook(item.Style) is { } look)
        {
            LookVariant theme = Application.Current?.ActualThemeVariant == ThemeVariant.Dark ? LookVariant.Dark : LookVariant.Light;
            if (Trails)
            {
                using var pixels = new SKBitmap(600, 240);
                using var canvas = new SKCanvas(pixels);
                canvas.Clear(SKColors.Transparent);
                TrailSample.Draw(canvas, pixels.Width, pixels.Height, LookTrailColors.ForStyle(item.Style.Id) ?? LookTrailColors.ColorsOf(look, theme));
                using SKData data = pixels.Encode(SKEncodedImageFormat.Png, 100);
                using Stream stream = data.AsStream();
                TrailImage = new Bitmap(stream);
            }
            else
            {
                TileSample = _looks.SampleTile(look, theme, item.Style.IsMastery);
                Ink = new SolidColorBrush(item.Style.IsMastery ? Color.FromRgb(43, 27, 12) : look.Colors[look.VariantFor(theme)]["TileText"]);
            }
        }

        OnPropertyChanged(nameof(TileSample));
        OnPropertyChanged(nameof(TrailImage));
        OnPropertyChanged(nameof(Ink));
        OnPropertyChanged(nameof(EquipLabel));
        OnPropertyChanged(nameof(Requirement));
        OnPropertyChanged(nameof(CanEquip));
        EquipCommand.RaiseCanExecuteChanged();
        previousSkin?.Dispose();
        previousTrail?.Dispose();
    }

    private async Task EquipAsync()
    {
        if (!CanEquip || Selected is not { } item)
        {
            return;
        }

        _busy = true;
        EquipCommand.RaiseCanExecuteChanged();
        try
        {
            if (await _looks.EquipStyleAsync(item.Style).ConfigureAwait(true) && !_disposed)
            {
                Feedback = $"{item.Style.Name} equipped";
                Reload(item.Style.Id);
            }
        }
        catch (Exception error) when (error is SqliteException or IOException)
        {
            Feedback = "The selection couldn't be saved. Try again.";
        }
        finally
        {
            _busy = false;
            OnPropertyChanged(nameof(Feedback));
            OnPropertyChanged(nameof(CanEquip));
            EquipCommand.RaiseCanExecuteChanged();
        }
    }
}
