// <copyright file="IFlushesOnExit.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>A screen that finishes in-flight local persistence before the desktop lifetime ends.</summary>
public interface IFlushesOnExit
{
    /// <summary>Finishes the screen's outstanding save work.</summary>
    /// <returns>The pending writes.</returns>
    Task FlushForExitAsync();
}
