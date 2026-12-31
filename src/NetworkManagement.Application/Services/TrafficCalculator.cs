// Responsible for Traffic Calculator Only

namespace NetworkManagement.Application.Services;

public static class TrafficCalculator
{
    public static double CalculateTotal(
        double upload,
        double download
    )
    {
        return upload + download;
    }

    public static double CalculateAverage(
        double total,
        int packetCount
    )
    {
        if (packetCount == 0)
        {
            return 0;
        }

        return total / packetCount;
    }

    public static string GetTrafficLevel(double traffic)
    {
        if (traffic > 1000)
        {
            return "HIGH";
        }
        else if (traffic > 500)
        {
            return "MEDIUM";
        }
        else
        {
            return "LOW";
        }
    }
}