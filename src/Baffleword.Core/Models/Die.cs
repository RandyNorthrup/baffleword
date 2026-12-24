// <copyright file="Die.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Models;

using Baffleword.Core.Random;

/// <summary>
/// Represents a single Baffleword die with 6 faces.
/// </summary>
public sealed class Die
{
    private readonly string[] _faces;

    /// <summary>
    /// Initializes a new instance of the <see cref="Die"/> class.
    /// </summary>
    /// <param name="faces">The 6 face values of this die.</param>
    public Die(params string[] faces)
    {
        ArgumentNullException.ThrowIfNull(faces);

        if (faces.Length != 6)
        {
            throw new ArgumentException("A die must have exactly 6 faces.", nameof(faces));
        }

        _faces = faces.Select(f => f.ToUpperInvariant()).ToArray();
    }

    /// <summary>
    /// Gets the face values of this die.
    /// </summary>
    public IReadOnlyList<string> Faces => _faces;

    /// <summary>
    /// Rolls this die using the provided random source and returns the selected face.
    /// </summary>
    /// <param name="random">The random source; one <see cref="IRandomSource.NextInt(int)"/> draw picks the face.</param>
    /// <returns>The randomly selected face value.</returns>
    public string Roll(IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return _faces[random.NextInt(_faces.Length)];
    }
}
