// <copyright file="NoLooks.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using Baffleword.App.Looks;
using Moq;

/// <summary>
/// A look service for screens whose tests are not about the looks: as when the shipped looks can't be read, it offers no
/// scapes, so the Play hub shows no Scape buttons.
/// </summary>
internal static class NoLooks
{
    public static ILookService Service()
    {
        var looks = new Mock<ILookService>();
        looks.Setup(l => l.ScapesFor(It.IsAny<ScapeFamily>())).Returns([]);
        return looks.Object;
    }
}
