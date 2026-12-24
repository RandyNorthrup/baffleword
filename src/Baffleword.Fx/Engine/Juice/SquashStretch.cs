// <copyright file="SquashStretch.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Volume-preserving squash and stretch driven by a damped spring around rest. A positive deformation stretches
/// horizontally and squashes vertically; <see cref="ScaleX"/> × <see cref="ScaleY"/> stays 1.
/// </summary>
public record struct SquashStretch
{
    /// <summary>The default spring stiffness.</summary>
    public const float DefaultStiffness = 420f;

    /// <summary>The default spring damping.</summary>
    public const float DefaultDamping = 16f;

    private const float MaxSubstep = 1f / 240f;
    private const float MaxDeformation = 0.6f;

    /// <summary>Gets the current deformation; zero is at rest.</summary>
    public float Deformation { get; private set; }

    /// <summary>Gets the current deformation velocity.</summary>
    public float Velocity { get; private set; }

    /// <summary>Gets the horizontal scale.</summary>
    public readonly float ScaleX => 1f + Deformation;

    /// <summary>Gets the vertical scale.</summary>
    public readonly float ScaleY => 1f / (1f + Deformation);

    /// <summary>Gets a value indicating whether the spring has settled.</summary>
    public readonly bool IsSettled => MathF.Abs(Deformation) < 1e-4f && MathF.Abs(Velocity) < 1e-3f;

    /// <summary>
    /// Adds an impulse; positive stretches horizontally.
    /// </summary>
    /// <param name="velocity">The velocity to add.</param>
    public void Kick(float velocity) => Velocity += velocity;

    /// <summary>
    /// Advances the spring with sub-steps for stability at any frame time.
    /// </summary>
    /// <param name="delta">The time step in seconds.</param>
    /// <param name="stiffness">The spring stiffness.</param>
    /// <param name="damping">The damping.</param>
    public void Step(float delta, float stiffness = DefaultStiffness, float damping = DefaultDamping)
    {
        float remaining = delta;
        while (remaining > 0f)
        {
            float h = Math.Min(remaining, MaxSubstep);
            Velocity += ((-stiffness * Deformation) - (damping * Velocity)) * h;
            Deformation = Math.Clamp(Deformation + (Velocity * h), -MaxDeformation, MaxDeformation);
            remaining -= h;
        }
    }

    /// <summary>
    /// Returns to rest immediately.
    /// </summary>
    public void Reset()
    {
        Deformation = 0f;
        Velocity = 0f;
    }
}
