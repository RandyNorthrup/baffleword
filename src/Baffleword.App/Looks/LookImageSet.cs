// <copyright file="LookImageSet.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Collections.Frozen;

/// <summary>
/// One piece of art in each theme variant of a look: the full paths of its image files.
/// </summary>
public sealed class LookImageSet
{
    private readonly FrozenDictionary<LookVariant, string> _paths;

    /// <summary>
    /// Initializes a new instance of the <see cref="LookImageSet"/> class.
    /// </summary>
    /// <param name="paths">The image file of each variant.</param>
    public LookImageSet(IReadOnlyDictionary<LookVariant, string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths.ToFrozenDictionary();
    }

    /// <summary>
    /// Gets the variants this art exists in.
    /// </summary>
    public IReadOnlyCollection<LookVariant> Variants => _paths.Keys;

    /// <summary>
    /// Gets the image file of a variant.
    /// </summary>
    /// <param name="variant">The variant.</param>
    /// <returns>The full path of the file.</returns>
    /// <exception cref="KeyNotFoundException">The art has no image for the variant.</exception>
    public string For(LookVariant variant) =>
        _paths.TryGetValue(variant, out string? path)
            ? path
            : throw new KeyNotFoundException($"No {variant} image.");
}
