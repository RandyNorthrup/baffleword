// <copyright file="ApplicationLookResourceTarget.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia;
using Avalonia.Controls;

/// <summary>
/// Merges the showing look's dictionary into an Avalonia application's resources. Application resources outrank the
/// app styles' palette, so a look's color tokens override the palette while it shows.
/// </summary>
public sealed class ApplicationLookResourceTarget : ILookResourceTarget
{
    private readonly Application _application;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplicationLookResourceTarget"/> class.
    /// </summary>
    /// <param name="application">The application.</param>
    public ApplicationLookResourceTarget(Application application)
    {
        _application = application ?? throw new ArgumentNullException(nameof(application));
    }

    /// <inheritdoc/>
    public void Swap(IResourceDictionary? previous, IResourceDictionary replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        IList<IResourceProvider> merged = _application.Resources.MergedDictionaries;
        int index = previous is null ? -1 : merged.IndexOf(previous);
        if (index >= 0)
        {
            merged[index] = replacement;
        }
        else
        {
            merged.Add(replacement);
        }
    }
}
