// <copyright file="SkslShaderEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// A shader effect written in SkSL. The program compiles once in the constructor (failing loudly with the compiler
/// output); a binder maps <see cref="FxShaderParameters"/> onto the program's uniforms and child shaders for each
/// instance. The effect owns the compiled program.
/// </summary>
public sealed class SkslShaderEffect : IFxShaderEffect
{
    private readonly SKRuntimeEffect _effect;
    private readonly Action<SKRuntimeEffectUniforms, SKRuntimeEffectChildren, FxShaderParameters> _bind;

    /// <summary>
    /// Initializes a new instance of the <see cref="SkslShaderEffect"/> class.
    /// </summary>
    /// <param name="name">The unique effect name.</param>
    /// <param name="source">The complete SkSL source with a <c>half4 main(float2 xy)</c> entry point.</param>
    /// <param name="bind">Sets the program's uniforms (and child shaders, if any) from the parameters.</param>
    /// <exception cref="InvalidOperationException">The program does not compile.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Maintainability",
        "CA1508:Avoid dead conditional code",
        Justification = "SkiaSharp annotates SKRuntimeEffect.CreateShader as non-null, but it returns null on a compile error.")]
    public SkslShaderEffect(
        string name,
        string source,
        Action<SKRuntimeEffectUniforms, SKRuntimeEffectChildren, FxShaderParameters> bind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentNullException.ThrowIfNull(bind);
        Name = name;
        _bind = bind;
        _effect = SKRuntimeEffect.CreateShader(source, out string? errors)
            ?? throw new InvalidOperationException($"SkSL effect '{name}' failed to compile: {errors}");
        UniformNames = [.. _effect.Uniforms];
        ChildNames = [.. _effect.Children];
    }

    /// <inheritdoc/>
    public string Name { get; }

    /// <summary>Gets the names of the program's uniforms.</summary>
    public IReadOnlyList<string> UniformNames { get; }

    /// <summary>Gets the names of the program's child shaders.</summary>
    public IReadOnlyList<string> ChildNames { get; }

    /// <inheritdoc/>
    public SKShader CreateShader(in FxShaderParameters parameters)
    {
        // Fresh uniform and child sets per instance. (SKRuntimeShaderBuilder is not used: disposing it also
        // disposes the runtime effect, which would free the compiled program after the first instance.)
        using var uniforms = new SKRuntimeEffectUniforms(_effect);
        using var children = new SKRuntimeEffectChildren(_effect);
        _bind(uniforms, children, parameters);
        return _effect.ToShader(uniforms, children);
    }

    /// <inheritdoc/>
    public void Dispose() => _effect.Dispose();
}
