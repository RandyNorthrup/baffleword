// <copyright file="HeadlessRenderGroup.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Xunit;

/// <summary>
/// Groups every headless render test into one serial xUnit collection: they share one Avalonia
/// session and its single UI thread.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HeadlessRenderGroup
{
    /// <summary>
    /// The collection name.
    /// </summary>
    public const string Name = "Headless render";

    private HeadlessRenderGroup()
    {
    }
}
