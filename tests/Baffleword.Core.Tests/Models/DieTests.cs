// <copyright file="DieTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Models;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Moq;
using Xunit;

/// <summary>
/// Tests for the <see cref="Die"/> class.
/// </summary>
public sealed class DieTests
{
    private static readonly string[] _expectedFaces = ["A", "B", "C", "D", "E", "F"];

    [Fact]
    public void Constructor_WithValidFaces_CreatesInstance()
    {
        var die = new Die("A", "B", "C", "D", "E", "F");

        die.Faces.Should().HaveCount(6);
        die.Faces.Should().BeEquivalentTo(_expectedFaces);
    }

    [Fact]
    public void Constructor_WithWrongFaceCount_ThrowsArgumentException()
    {
        Action act = () => new Die("A", "B", "C");

        act.Should().Throw<ArgumentException>().WithMessage("*6 faces*");
    }

    [Fact]
    public void Constructor_WithNull_ThrowsArgumentNullException()
    {
        Action act = () => new Die(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Faces_AreConvertedToUpperCase()
    {
        var die = new Die("a", "b", "c", "d", "e", "f");

        die.Faces.Should().BeEquivalentTo(_expectedFaces);
    }

    [Fact]
    public void Roll_ReturnsOneOfTheFaces()
    {
        var die = new Die("A", "B", "C", "D", "E", "F");
        SeededRandomSource random = SeededRandomSource.FromSeed(42);

        string result = die.Roll(random);

        die.Faces.Should().Contain(result);
    }

    [Fact]
    public void Roll_TakesOneDrawOverTheSixFaces()
    {
        var die = new Die("A", "B", "C", "D", "E", "F");
        var random = new Mock<IRandomSource>(MockBehavior.Strict);
        random.Setup(r => r.NextInt(6)).Returns(4);

        string result = die.Roll(random.Object);

        result.Should().Be("E");
        random.Verify(r => r.NextInt(6), Times.Once);
    }

    [Fact]
    public void Roll_WithNullRandom_ThrowsArgumentNullException()
    {
        var die = new Die("A", "B", "C", "D", "E", "F");

        Action act = () => die.Roll(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
