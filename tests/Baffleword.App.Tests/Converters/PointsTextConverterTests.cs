// <copyright file="PointsTextConverterTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Converters;

using System.Globalization;
using AwesomeAssertions;
using Baffleword.App.Converters;
using Xunit;

/// <summary>
/// A score shows with its unit, in the singular for one.
/// </summary>
public sealed class PointsTextConverterTests
{
    [Theory]
    [InlineData(0, "0 points")]
    [InlineData(1, "1 point")]
    [InlineData(8, "8 points")]
    public void AScore_ShowsWithItsUnit(int score, string expected)
    {
        PointsTextConverter.Instance.Convert(score, typeof(string), null, CultureInfo.InvariantCulture).Should().Be(expected);
    }

    [Fact]
    public void AnythingElse_ShowsNothing()
    {
        PointsTextConverter.Instance.Convert(null, typeof(string), null, CultureInfo.InvariantCulture).Should().Be(string.Empty);
    }
}
