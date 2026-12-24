// <copyright file="ILookResourceTarget.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia.Controls;

/// <summary>
/// Where the showing look's resource dictionary is merged (the application's resources in the game), abstracted so
/// the look service can be tested without an Avalonia platform.
/// </summary>
public interface ILookResourceTarget
{
    /// <summary>
    /// Replaces the merged look dictionary: <paramref name="replacement"/> takes <paramref name="previous"/>'s place, or
    /// is added when there was none.
    /// </summary>
    /// <param name="previous">The dictionary being replaced, or <see langword="null"/> for the first look.</param>
    /// <param name="replacement">The new look's dictionary.</param>
    void Swap(IResourceDictionary? previous, IResourceDictionary replacement);
}
