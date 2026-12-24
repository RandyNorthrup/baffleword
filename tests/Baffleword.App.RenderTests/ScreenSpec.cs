// <copyright file="ScreenSpec.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Controls;
using Avalonia.Styling;

/// <summary>
/// One screen to render: how to build it for a theme, the window size, and an optional step after
/// it is shown (for example expanding a section).
/// </summary>
/// <param name="Id">The capture file stem, for example "01-main-menu".</param>
/// <param name="Create">Builds the view (with its view model as DataContext) for a theme variant.</param>
/// <param name="Width">The window client width.</param>
/// <param name="Height">The window client height.</param>
/// <param name="AfterShow">An optional step run after the window is shown.</param>
internal sealed record ScreenSpec(
    string Id,
    Func<ThemeVariant, Control> Create,
    double Width = 900,
    double Height = 700,
    Action<Window>? AfterShow = null);
