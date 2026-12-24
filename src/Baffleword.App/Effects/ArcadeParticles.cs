// <copyright file="ArcadeParticles.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Avalonia.Platform;
using Baffleword.Fx.Engine;
using Serilog;

/// <summary>
/// The Arcade's particle sheet: the art library's nine leaves (six greens matching the vines, three autumn leaves), in a
/// 3 x 3 grid, which the arcade overlay's particles draw from (a cut vine's leaves, a gust's). It is decoded once and
/// kept for the game's life; each engine copies it into its own atlas.
/// </summary>
public static class ArcadeParticles
{
    /// <summary>The folder of the Arcade's particle sheets, as resources.</summary>
    public const string Folder = "avares://Baffleword/Assets/Arcade/Particles/";

    /// <summary>The leaf sheet's file.</summary>
    public const string LeavesFile = "leaf_particles.png";

    private const int LeafColumns = 3;
    private const int LeafRows = 3;

    private static readonly Lazy<FxParticleSheet?> _leaves = new(LoadLeaves);

    /// <summary>Gets the leaf sheet, or <see langword="null"/> when it can't be read (the leaves then fall as flakes).</summary>
    public static FxParticleSheet? Leaves => _leaves.Value;

    private static FxParticleSheet? LoadLeaves()
    {
        var uri = new Uri(Folder + LeavesFile);
        try
        {
            if (!AssetLoader.Exists(uri))
            {
                Log.Warning("The Arcade's leaf sheet {SheetUri} does not exist", uri);
                return null;
            }

            using Stream stream = AssetLoader.Open(uri);
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return FxParticleSheet.Decode(buffer.ToArray(), LeafColumns, LeafRows);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Warning(ex, "The Arcade's leaf sheet {SheetUri} could not be read", uri);
            return null;
        }
    }
}
