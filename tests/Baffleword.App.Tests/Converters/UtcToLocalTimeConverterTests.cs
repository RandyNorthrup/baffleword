// <copyright file="UtcToLocalTimeConverterTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Converters;

using System.Globalization;
using Avalonia.Data.Converters;
using AwesomeAssertions;
using Baffleword.App.Converters;
using Xunit;

public sealed class UtcToLocalTimeConverterTests
{
    private readonly UtcToLocalTimeConverter _sut = new();

    [Fact]
    public void Convert_UtcDateTime_ReturnsSameInstantInLocalTime()
    {
        DateTime utc = new(2026, 1, 15, 18, 30, 0, DateTimeKind.Utc);

        // Expected value comes from TimeZoneInfo, an API independent of DateTime.ToLocalTime().
        DateTime expected = TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.Local);

        object? result = _sut.Convert(utc, typeof(string), null, CultureInfo.InvariantCulture);

        DateTime local = result.Should().BeOfType<DateTime>().Subject;
        local.Kind.Should().Be(DateTimeKind.Local);
        local.Ticks.Should().Be(expected.Ticks);
        local.ToUniversalTime().Should().Be(utc);
    }

    [Fact]
    public void Convert_UnspecifiedDateTime_IsTreatedAsUtc()
    {
        DateTime unspecified = new(2026, 7, 4, 9, 15, 0, DateTimeKind.Unspecified);
        DateTime sameInstantUtc = new(2026, 7, 4, 9, 15, 0, DateTimeKind.Utc);
        DateTime expected = TimeZoneInfo.ConvertTimeFromUtc(sameInstantUtc, TimeZoneInfo.Local);

        object? result = _sut.Convert(unspecified, typeof(string), null, CultureInfo.InvariantCulture);

        DateTime local = result.Should().BeOfType<DateTime>().Subject;
        local.Kind.Should().Be(DateTimeKind.Local);
        local.Ticks.Should().Be(expected.Ticks);
    }

    [Fact]
    public void Convert_LocalDateTime_IsReturnedUnchanged()
    {
        DateTime alreadyLocal = new(2026, 3, 9, 23, 45, 12, DateTimeKind.Local);

        object? result = _sut.Convert(alreadyLocal, typeof(string), null, CultureInfo.InvariantCulture);

        DateTime local = result.Should().BeOfType<DateTime>().Subject;
        local.Kind.Should().Be(DateTimeKind.Local);
        local.Ticks.Should().Be(alreadyLocal.Ticks);
    }

    [Fact]
    public void Convert_Null_ReturnsNull()
    {
        object? result = _sut.Convert(null, typeof(string), null, CultureInfo.InvariantCulture);

        result.Should().BeNull();
    }

    [Fact]
    public void Convert_NonDateTimeValue_IsPassedThroughUnchanged()
    {
        string notADate = "not a date";
        DateTimeOffset offset = new(2026, 1, 15, 18, 30, 0, TimeSpan.FromHours(2));

        _sut.Convert(notADate, typeof(string), null, CultureInfo.InvariantCulture).Should().BeSameAs(notADate);
        _sut.Convert(offset, typeof(string), null, CultureInfo.InvariantCulture).Should().Be(offset);
    }

    [Fact]
    public void ConvertBack_ThrowsNotSupportedException()
    {
        DateTime local = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Local);

        Action act = () => _sut.ConvertBack(local, typeof(DateTime), null, CultureInfo.InvariantCulture);

        act.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void Convert_ComposedWithBindingStringFormat_FormatsTheLocalDate()
    {
        // Mirrors the XAML bindings: Converter={StaticResource UtcToLocalTimeConverter}, StringFormat='{}{0:MMM d, yyyy}'.
        DateTime utc = new(2026, 1, 15, 18, 30, 0, DateTimeKind.Utc);
        string expected = TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.Local).ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
        StringFormatValueConverter binding = new("{0:MMM d, yyyy}", _sut);

        object? result = binding.Convert(utc, typeof(string), null, CultureInfo.InvariantCulture);

        result.Should().Be(expected);
    }
}
