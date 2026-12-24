// <copyright file="LookAmbient.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Collections.Immutable;
using Baffleword.Fx.Engine;

/// <summary>
/// Turns a look's particles into the ambient layers its scenes run: one tuned layer per emitter, drawing the emitter's
/// frames from the look's sheet with its motion (see <see cref="SheetAmbient"/>).
/// </summary>
public static class LookAmbient
{
    /// <summary>
    /// Builds a look's ambient layers.
    /// </summary>
    /// <param name="lookId">The look's id, for the layers' names.</param>
    /// <param name="particles">The look's particles.</param>
    /// <returns>One layer per emitter, in look.json's order.</returns>
    public static ImmutableArray<FxAmbientSpec> Layers(string lookId, LookParticles particles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lookId);
        ArgumentNullException.ThrowIfNull(particles);
        ImmutableArray<FxAmbientSpec>.Builder layers = ImmutableArray.CreateBuilder<FxAmbientSpec>(particles.Emitters.Count);
        for (int i = 0; i < particles.Emitters.Count; i++)
        {
            LookParticleEmitter emitter = particles.Emitters[i];
            layers.Add(SheetAmbient.Layer(
                $"{lookId}/{i + 1}-{emitter.Motion}",
                emitter.Motion,
                [.. emitter.Frames.Select(frame => frame.ToSprite())],
                emitter.Rate,
                emitter.Size,
                emitter.Region,
                emitter.Angle));
        }

        return layers.MoveToImmutable();
    }
}
