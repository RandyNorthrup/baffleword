// <copyright file="AchievementsViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Baffleword.App.Navigation;
using Baffleword.Core.Models;
using Baffleword.Core.Services;

/// <summary>
/// ViewModel for the achievements view: the available achievements grouped into category sections,
/// with progress on counter achievements and secret achievements hidden until unlocked.
/// </summary>
public sealed class AchievementsViewModel : ViewModelBase, IEscapeHandler
{
    private readonly INavigationService _navigation;

    /// <summary>
    /// Initializes a new instance of the <see cref="AchievementsViewModel"/> class.
    /// </summary>
    /// <param name="achievementService">The achievement service.</param>
    /// <param name="navigation">The navigation service.</param>
    public AchievementsViewModel(IAchievementService achievementService, INavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(achievementService);
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));

        BackCommand = new RelayCommand(OnBack);

        CultureInfo culture = CultureInfo.CurrentCulture;
        IReadOnlyList<Achievement> achievements = achievementService.GetAllAchievements() ?? [];
        Achievements = new ObservableCollection<AchievementCardViewModel>(
            achievements.Select(a => new AchievementCardViewModel(a, achievementService.GetProgress(a), culture)));

        // Sections follow the category order; achievements without a category come last.
        Sections = new ObservableCollection<AchievementSectionViewModel>(Achievements
            .GroupBy(card => card.Category)
            .OrderBy(group => group.Key.HasValue ? (int)group.Key.Value : int.MaxValue)
            .Select(group => new AchievementSectionViewModel(group.Key, [.. group])));

        Summary = string.Format(culture, "{0} of {1} unlocked", Achievements.Count(a => a.IsUnlocked), Achievements.Count);
    }

    /// <summary>
    /// Gets every available achievement's card, in catalog order.
    /// </summary>
    public ObservableCollection<AchievementCardViewModel> Achievements { get; }

    /// <summary>
    /// Gets the category sections, in display order.
    /// </summary>
    public ObservableCollection<AchievementSectionViewModel> Sections { get; }

    /// <summary>
    /// Gets the overall summary, for example "12 of 26 unlocked".
    /// </summary>
    public string Summary { get; }

    /// <summary>
    /// Gets the command to go back to the main menu.
    /// </summary>
    public ICommand BackCommand { get; }

    /// <summary>
    /// Answers Escape as Back.
    /// </summary>
    /// <returns><see langword="true"/> when the screen went back.</returns>
    public bool HandleEscape() => IEscapeHandler.Run(BackCommand);

    private void OnBack()
    {
        _navigation.NavigateTo<MainMenuViewModel>();
    }
}
