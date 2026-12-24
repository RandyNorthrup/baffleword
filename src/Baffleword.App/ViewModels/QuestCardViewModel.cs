// <copyright file="QuestCardViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Baffleword.Core.Arcade;

/// <summary>The live progress, reward and claim action for one daily quest.</summary>
public sealed class QuestCardViewModel
{
    /// <summary>Initializes a new instance of the <see cref="QuestCardViewModel"/> class.</summary>
    /// <param name="standing">Saved progress.</param>
    /// <param name="claim">Takes the earned reward.</param>
    public QuestCardViewModel(QuestStanding standing, Action<string> claim)
    {
        ArgumentNullException.ThrowIfNull(standing);
        ArgumentNullException.ThrowIfNull(claim);
        Standing = standing;
        Claim = new RelayCommand(() => claim(standing.Quest.Id), () => standing.Ready);
    }

    /// <summary>Gets the underlying progress.</summary>
    public QuestStanding Standing { get; }

    /// <summary>Gets the earned progress in player-facing form.</summary>
    public string Progress => $"{Standing.Count} of {Standing.Quest.Target}";

    /// <summary>Gets the reward description.</summary>
    public string Reward => Standing.Quest.Gem ? $"{Standing.Quest.Coins} coins + a Gem charge" : $"{Standing.Quest.Coins} coins";

    /// <summary>Gets the action that credits the bank.</summary>
    public RelayCommand Claim { get; }
}
