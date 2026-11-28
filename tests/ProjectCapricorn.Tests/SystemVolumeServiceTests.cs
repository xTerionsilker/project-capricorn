using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class SystemVolumeServiceTests
{
    [Theory]
    [InlineData("0", 0)]
    [InlineData("50", 50)]
    [InlineData("100%", 100)]
    [InlineData("25 процентов", 25)]
    [InlineData("десять", 10)]
    [InlineData("двадцать пять", 25)]
    [InlineData("пятьдесят процентов", 50)]
    [InlineData("сто", 100)]
    public void TryParsePercent_ValidInputs_ReturnsExpectedPercent(string input, int expected)
    {
        bool ok = SystemVolumeService.TryParsePercent(input, out int actual);

        Assert.True(ok);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-5")]
    [InlineData("150")]
    [InlineData("много")]
    public void TryParsePercent_InvalidInputs_ReturnsFalse(string input)
    {
        bool ok = SystemVolumeService.TryParsePercent(input, out _);

        Assert.False(ok);
    }
}