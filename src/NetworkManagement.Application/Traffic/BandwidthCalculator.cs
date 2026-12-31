namespace NetworkManagement.Application.Traffic;

public static class BandwidthCalculator
{
    public static double BitsPerSecond(long bytes, double durationMs) =>
        durationMs <= 0 ? 0 : bytes * 8000.0 / durationMs;
}
