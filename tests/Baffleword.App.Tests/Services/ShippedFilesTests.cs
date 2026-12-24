// <copyright file="ShippedFilesTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using AwesomeAssertions;
using Baffleword.App.Services;
using Xunit;

/// <summary>The shipped files are found next to the program, and in the resources of a Mac app.</summary>
public sealed class ShippedFilesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("baffleword-shipped-").FullName;

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void InAMacApp_TheyAreInItsResources()
    {
        string program = Directory.CreateDirectory(Path.Combine(_root, "Baffleword.app", "Contents", "MacOS")).FullName;
        string resources = Directory.CreateDirectory(Path.Combine(_root, "Baffleword.app", "Contents", "Resources")).FullName;

        ShippedFiles.FolderFor(program + Path.DirectorySeparatorChar).Should().Be(resources);
    }

    [Theory]
    [InlineData("Baffleword", true)]
    [InlineData("MacOS", false)]
    public void AnywhereElse_TheyAreNextToTheProgram(string folder, bool besideResources)
    {
        string program = Directory.CreateDirectory(Path.Combine(_root, folder)).FullName;
        if (besideResources)
        {
            Directory.CreateDirectory(Path.Combine(_root, "Resources"));
        }

        ShippedFiles.FolderFor(program + Path.DirectorySeparatorChar).Should().Be(program);
    }

    [Fact]
    public void TheGamesOwn_AreAllThere()
    {
        File.Exists(ShippedFiles.PathTo("THIRD-PARTY-NOTICES.md")).Should().BeTrue();
        Directory.Exists(ShippedFiles.PathTo("Assets", "Looks")).Should().BeTrue();
    }
}
