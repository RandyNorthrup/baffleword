// <copyright file="BossStageView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia.Controls;
using Baffleword.App.ViewModels;

/// <summary>
/// The boss artwork above the board. The sprite reports when an act ends or an attack reaches its impact.
/// </summary>
public sealed partial class BossStageView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BossStageView"/> class.
    /// </summary>
    public BossStageView()
    {
        InitializeComponent();
        Sprite.ActFinished += (_, e) => (DataContext as BossStageViewModel)?.Finished(e.Act);
        Sprite.ImpactReached += (_, e) => (DataContext as BossStageViewModel)?.Struck(e.Act);
    }
}
