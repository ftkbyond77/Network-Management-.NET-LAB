using NetworkManagement.Application.Services;

namespace NetworkManagement.UnitTests;

public class TrafficCalculatorTests
{
    [Fact]
    public void Total_is_upload_plus_download() =>
        TrafficCalculator.CalculateTotal(120.5, 850.8).Should().BeApproximately(971.3, 0.0001);

    [Theory]
    [InlineData(100, 4, 25)]
    [InlineData(100, 0, 0)]
    public void Average_handles_zero_packets(double total, int count, double expected) =>
        TrafficCalculator.CalculateAverage(total, count).Should().Be(expected);

    [Theory]
    [InlineData(500, "LOW")]
    [InlineData(500.1, "MEDIUM")]
    [InlineData(1000, "MEDIUM")]
    [InlineData(1000.1, "HIGH")]
    public void Level_changes_just_above_each_threshold(double traffic, string expected) =>
        TrafficCalculator.GetTrafficLevel(traffic).Should().Be(expected);
}
