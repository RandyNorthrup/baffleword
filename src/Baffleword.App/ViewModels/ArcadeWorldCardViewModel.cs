// <copyright file="ArcadeWorldCardViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Avalonia.Media;
using Baffleword.Core.Arcade;

/// <summary>
/// One world on the Arcade hub, as a picture card: the world's thumbnail with its name over the art (muted while
/// the world is locked), its stars and levels as chips or the stars it still needs, and its Play button when it has
/// levels to play.
/// </summary>
public sealed class ArcadeWorldCardViewModel : ViewModelBase, IDisposable
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeWorldCardViewModel"/> class.
    /// </summary>
    /// <param name="standing">The world and the player's standing in it.</param>
    /// <param name="totalStars">The player's stars across every world.</param>
    /// <param name="play">What playing it does.</param>
    /// <param name="thumbnail">The world's thumbnail (muted while locked), which the card owns; none without its look.</param>
    public ArcadeWorldCardViewModel(WorldStanding standing, int totalStars, Action<ArcadeWorld> play, IImage? thumbnail = null)
    {
        ArgumentNullException.ThrowIfNull(play);
        Standing = standing ?? throw new ArgumentNullException(nameof(standing));
        TotalStars = totalStars;
        Accent = new SolidColorBrush(Color.TryParse(standing.World.Color, out Color color) ? color : Colors.SlateGray);
        PlayCommand = new RelayCommand(() => play(standing.World), () => CanPlay);
        Thumbnail = thumbnail;
    }

    /// <summary>Gets the world's thumbnail, muted while the world is locked; none without its look.</summary>
    public IImage? Thumbnail { get; private set; }

    /// <summary>Gets a value indicating whether the card has its picture.</summary>
    public bool HasThumbnail => Thumbnail is not null;

    /// <summary>Gets the levels chip: "3 of 10 levels" for a world with levels; empty otherwise.</summary>
    public string LevelsText => Standing.World.IsPlayable
        ? string.Create(CultureInfo.InvariantCulture, $"{Standing.LevelsCleared} of {Standing.World.Levels.Count} levels")
        : string.Empty;

    /// <summary>Gets the lock chip: the stars a locked world still needs, for example "12 more stars".</summary>
    public string UnlockText
    {
        get
        {
            int needed = Math.Max(0, Standing.World.StarsToUnlock - TotalStars);
            return string.Create(CultureInfo.InvariantCulture, $"{needed} more {(needed == 1 ? "star" : "stars")}");
        }
    }

    /// <summary>Gets a value indicating whether the world is reached but its levels come in a later update.</summary>
    public bool IsComingLater => Standing.IsReached && !Standing.World.IsPlayable;

    /// <summary>Gets the world and the player's standing in it.</summary>
    public WorldStanding Standing { get; }

    /// <summary>Gets the player's stars across every world.</summary>
    public int TotalStars { get; }

    /// <summary>Gets the world's id.</summary>
    public string Id => Standing.World.Id;

    /// <summary>Gets the world's name.</summary>
    public string Name => Standing.World.Name;

    /// <summary>Gets the world's number in the run of worlds.</summary>
    public string OrderText => Standing.World.Order.ToString(CultureInfo.InvariantCulture);

    /// <summary>Gets the world's color.</summary>
    public IBrush Accent { get; }

    /// <summary>Gets a value indicating whether the world is reached.</summary>
    public bool IsReached => Standing.IsReached;

    /// <summary>Gets a value indicating whether the world is locked.</summary>
    public bool IsLocked => !Standing.IsReached;

    /// <summary>Gets a value indicating whether the world can be played: reached, with levels.</summary>
    public bool CanPlay => Standing.IsPlayable;

    /// <summary>Gets the stars line: "12 of 30 stars", or what unlocks the world.</summary>
    public string StarsText => Standing.World.IsPlayable
        ? string.Create(CultureInfo.InvariantCulture, $"{Standing.Stars} of {Standing.MaximumStars} stars")
        : string.Empty;

    /// <summary>Gets the state line: levels cleared, what it takes to unlock, or that its levels come later.</summary>
    public string StateText
    {
        get
        {
            if (!Standing.IsReached)
            {
                int needed = Math.Max(0, Standing.World.StarsToUnlock - TotalStars);
                return string.Create(CultureInfo.InvariantCulture, $"Locked · {needed} more {(needed == 1 ? "star" : "stars")} to unlock");
            }

            return Standing.World.IsPlayable
                ? string.Create(CultureInfo.InvariantCulture, $"{Standing.LevelsCleared} of {Standing.World.Levels.Count} levels cleared")
                : "Reached · its levels come in a later update";
        }
    }

    /// <summary>Gets the name a screen reader says for the card.</summary>
    public string SpokenName => string.Create(CultureInfo.InvariantCulture, $"World {OrderText}, {Name}. {StateText}. {StarsText}");

    /// <summary>Gets the command that plays the world's Level Run.</summary>
    public RelayCommand PlayCommand { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        (Thumbnail as IDisposable)?.Dispose();
        Thumbnail = null;
    }
}
