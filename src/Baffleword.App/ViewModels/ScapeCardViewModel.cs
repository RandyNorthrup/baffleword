// <copyright file="ScapeCardViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Windows.Input;
using Avalonia.Media;
using Baffleword.App.Looks;

/// <summary>
/// One card of a scape picker: the scape's thumbnail and name, marked when it is seasonal or an Arcade world's scene,
/// and whether it is the scape the play style shows now. Picking it chooses that scape. The card owns its thumbnail.
/// </summary>
public sealed class ScapeCardViewModel : ViewModelBase, IDisposable
{
    /// <summary>The mark on a seasonal scape's card.</summary>
    public const string SeasonalMark = "Seasonal";

    /// <summary>The mark on the card of an Arcade world's scene.</summary>
    public const string WorldMark = "Arcade world";

    private bool _isChosen;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScapeCardViewModel"/> class.
    /// </summary>
    /// <param name="scape">The scape (or world look) the card offers.</param>
    /// <param name="thumbnail">Its thumbnail, which the card now owns, or <see langword="null"/> when it couldn't be read.</param>
    /// <param name="isChosen">Whether it is the scape the play style shows now.</param>
    /// <param name="picked">Called when the player picks the card.</param>
    public ScapeCardViewModel(LookDefinition scape, IImage? thumbnail, bool isChosen, Action<ScapeCardViewModel> picked)
    {
        ArgumentNullException.ThrowIfNull(scape);
        ArgumentNullException.ThrowIfNull(picked);
        Scape = scape;
        Thumbnail = thumbnail;
        _isChosen = isChosen;
        Mark = MarkOf(scape);
        PickCommand = new RelayCommand(() => picked(this));
    }

    /// <summary>Gets the scape the card offers.</summary>
    public LookDefinition Scape { get; }

    /// <summary>Gets the scape's id.</summary>
    public string Id => Scape.Id;

    /// <summary>Gets the scape's name.</summary>
    public string Name => Scape.Name;

    /// <summary>Gets the scape's thumbnail, or <see langword="null"/> when it couldn't be read.</summary>
    public IImage? Thumbnail { get; private set; }

    /// <summary>Gets the card's mark: "Seasonal", "Arcade world", or empty for none.</summary>
    public string Mark { get; }

    /// <summary>Gets a value indicating whether the card has a mark.</summary>
    public bool HasMark => Mark.Length > 0;

    /// <summary>Gets a value indicating whether the card is the scape the play style shows now.</summary>
    public bool IsChosen
    {
        get
        {
            return _isChosen;
        }

        internal set
        {
            if (SetProperty(ref _isChosen, value))
            {
                OnPropertyChanged(nameof(AutomationName));
            }
        }
    }

    /// <summary>Gets the card's accessible name, for example "Carnival Lights, Seasonal, chosen".</summary>
    public string AutomationName => string.Join(", ", new[] { Name, Mark, IsChosen ? "chosen" : string.Empty }.Where(part => part.Length > 0));

    /// <summary>Gets the command that picks this card's scape.</summary>
    public ICommand PickCommand { get; }

    /// <summary>
    /// Gets the mark a scape's card carries.
    /// </summary>
    /// <param name="scape">The scape.</param>
    /// <returns>"Seasonal" for a seasonal scape, "Arcade world" for a world's scene, otherwise empty.</returns>
    public static string MarkOf(LookDefinition scape)
    {
        ArgumentNullException.ThrowIfNull(scape);
        if (scape.Kind == LookKind.World)
        {
            return WorldMark;
        }

        return scape.Season is null ? string.Empty : SeasonalMark;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        (Thumbnail as IDisposable)?.Dispose();
        Thumbnail = null;
    }
}
