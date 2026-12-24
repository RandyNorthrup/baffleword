// <copyright file="MotionAwareTemplate.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia.Controls;
using Avalonia.Controls.Templates;

/// <summary>
/// Wraps an item template and marks every item it builds with the <see cref="StillClass"/> class while reduced
/// motion is on. The class is added before the item is styled, so an entrance animation keyed on it (for example
/// the toast's slide-in, which only runs on <c>:not(.still)</c>) never starts rather than being stopped mid-way.
/// </summary>
public sealed class MotionAwareTemplate : IDataTemplate
{
    /// <summary>The class added to items built while reduced motion is on.</summary>
    public const string StillClass = "still";

    private readonly IDataTemplate _inner;
    private readonly Func<bool> _isReducedMotion;

    /// <summary>
    /// Initializes a new instance of the <see cref="MotionAwareTemplate"/> class.
    /// </summary>
    /// <param name="inner">The template that builds the items.</param>
    /// <param name="isReducedMotion">Reads whether reduced motion is on when an item is built.</param>
    public MotionAwareTemplate(IDataTemplate inner, Func<bool> isReducedMotion)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _isReducedMotion = isReducedMotion ?? throw new ArgumentNullException(nameof(isReducedMotion));
    }

    /// <inheritdoc/>
    public Control? Build(object? param)
    {
        Control? item = _inner.Build(param);
        if (item is not null && _isReducedMotion())
        {
            item.Classes.Add(StillClass);
        }

        return item;
    }

    /// <inheritdoc/>
    public bool Match(object? data) => _inner.Match(data);
}
