// <copyright file="ScapePickerViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using Baffleword.App.Looks;
using Microsoft.Extensions.Logging;

/// <summary>
/// The scape picker of one play-style family on the Play hub: a Scape button showing the scape the family's rounds show
/// now, which opens a card per scape the family is offered today, with thumbnails and names, the seasonal ones and the
/// Arcade worlds marked. Picking a card chooses that scape (applied at once if a round of the family shows), saves it
/// and closes the picker. The cards' thumbnails are loaded when the picker opens and freed when it closes; the picker
/// follows the Arcade's progress while it lives.
/// </summary>
public sealed class ScapePickerViewModel : ViewModelBase, IDisposable
{
    private readonly ILookService _looks;
    private readonly ILogger _logger;
    private string _currentName = string.Empty;
    private bool _hasScapes;
    private bool _isOpen;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScapePickerViewModel"/> class.
    /// </summary>
    /// <param name="family">The scape family.</param>
    /// <param name="looks">The look service.</param>
    /// <param name="logger">Receives a message when a choice cannot be saved.</param>
    public ScapePickerViewModel(ScapeFamily family, ILookService looks, ILogger logger)
    {
        _looks = looks ?? throw new ArgumentNullException(nameof(looks));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        Family = family;
        Title = TitleOf(family);
        OpenCommand = new RelayCommand(Open);
        CloseCommand = new RelayCommand(Close);
        _looks.ScapesChanged += OnScapesChanged;
        Refresh();
    }

    /// <summary>Gets the scape family.</summary>
    public ScapeFamily Family { get; }

    /// <summary>Gets the play styles the picker dresses, for example "Casual and Custom".</summary>
    public string Title { get; }

    /// <summary>Gets the picker's heading, for example "Casual and Custom Scape".</summary>
    public string Heading => $"{Title} Scape";

    /// <summary>Gets the line under the picker's heading: where the rounds take place, and for Casual, the worlds.</summary>
    public string Caption => Family switch
    {
        ScapeFamily.Casual => "Where Casual and Custom rounds take place. Every Arcade world you reach adds its scene here.",
        ScapeFamily.Daily => "Where the Daily and Practice rounds take place.",
        _ => "Where Tournament rounds take place.",
    };

    /// <summary>Gets the name of the scape the family's rounds show now; empty without a catalog.</summary>
    public string CurrentName
    {
        get
        {
            return _currentName;
        }

        private set
        {
            if (SetProperty(ref _currentName, value))
            {
                OnPropertyChanged(nameof(ButtonText));
                OnPropertyChanged(nameof(ButtonAutomationName));
            }
        }
    }

    /// <summary>Gets the Scape button's label, for example "Scape: Lazy Morning Café".</summary>
    public string ButtonText => $"Scape: {CurrentName}";

    /// <summary>Gets the Scape button's accessible name.</summary>
    public string ButtonAutomationName => $"{Title} scape: {CurrentName}. Choose another scape";

    /// <summary>Gets a value indicating whether the family has scapes to pick (none when the looks couldn't be read).</summary>
    public bool HasScapes
    {
        get => _hasScapes;
        private set => SetProperty(ref _hasScapes, value);
    }

    /// <summary>Gets a value indicating whether the picker's cards are open.</summary>
    public bool IsOpen
    {
        get => _isOpen;
        private set => SetProperty(ref _isOpen, value);
    }

    /// <summary>Gets the cards, one per scape the family is offered today, while the picker is open.</summary>
    public ObservableCollection<ScapeCardViewModel> Cards { get; } = [];

    /// <summary>Gets the command that opens the picker.</summary>
    public ICommand OpenCommand { get; }

    /// <summary>Gets the command that closes the picker without choosing.</summary>
    public ICommand CloseCommand { get; }

    /// <summary>Gets the task of the last choice, for tests.</summary>
    internal Task LastChoice { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Gets the play styles a family's picker dresses.
    /// </summary>
    /// <param name="family">The family.</param>
    /// <returns>The title.</returns>
    public static string TitleOf(ScapeFamily family) => family switch
    {
        ScapeFamily.Casual => "Casual and Custom",
        ScapeFamily.Daily => "Daily and Practice",
        _ => "Tournament",
    };

    /// <summary>
    /// Reads the family's scapes again: the scape shown now, whether there is one to pick, and the open cards.
    /// </summary>
    public void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        CurrentName = _looks.ScapeFor(Family)?.Name ?? string.Empty;
        HasScapes = _looks.ScapesFor(Family).Count > 0;
        if (IsOpen)
        {
            FillCards();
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
        _looks.ScapesChanged -= OnScapesChanged;
        ClearCards();
    }

    private void Open()
    {
        if (_disposed || IsOpen)
        {
            return;
        }

        CurrentName = _looks.ScapeFor(Family)?.Name ?? string.Empty;
        FillCards();
        IsOpen = Cards.Count > 0;
    }

    private void Close()
    {
        IsOpen = false;
        ClearCards();
    }

    private void FillCards()
    {
        ClearCards();
        string? showing = _looks.ScapeFor(Family)?.Id;
        foreach (LookDefinition scape in _looks.ScapesFor(Family))
        {
            Cards.Add(new ScapeCardViewModel(scape, _looks.LoadThumbnail(scape), string.Equals(scape.Id, showing, StringComparison.Ordinal), OnPicked));
        }
    }

    private void ClearCards()
    {
        foreach (ScapeCardViewModel card in Cards)
        {
            card.Dispose();
        }

        Cards.Clear();
    }

    private void OnPicked(ScapeCardViewModel picked)
    {
        foreach (ScapeCardViewModel card in Cards)
        {
            card.IsChosen = ReferenceEquals(card, picked);
        }

        LastChoice = ChooseAsync(picked.Scape);
        Close();
    }

    private async Task ChooseAsync(LookDefinition scape)
    {
        try
        {
            await _looks.ChooseScapeAsync(Family, scape.Id).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Could not choose the {Scape} scape for {Family} rounds", scape.Id, Family);
        }
        finally
        {
            CurrentName = _looks.ScapeFor(Family)?.Name ?? string.Empty;
        }
    }

    private void OnScapesChanged(object? sender, EventArgs e) => Refresh();
}
