// <copyright file="ScreenArea.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Avalonia;

/// <summary>
/// One connected screen as window placement sees it.
/// </summary>
/// <param name="WorkingArea">The screen's work area (without the taskbar or dock), in screen pixels.</param>
/// <param name="Scaling">Screen pixels per device-independent pixel on that screen.</param>
/// <param name="IsPrimary">Whether it is the primary screen.</param>
public readonly record struct ScreenArea(PixelRect WorkingArea, double Scaling, bool IsPrimary);
