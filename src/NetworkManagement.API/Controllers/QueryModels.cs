using System.ComponentModel.DataAnnotations;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Application.Validators;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.API.Controllers;

/// <summary>Either the last number of minutes, or an exact period in UTC.</summary>
public class TrafficQuery : IValidatableObject
{
    private const int MaxDays = 31;
    private static readonly int[] BucketSizes = [5, 10, 30, 60, 300, 900, 3600, 10_800, 21_600];

    [Range(1, MaxDays * 24 * 60)]
    public int Minutes { get; init; } = 60;
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
    public int? CollectorId { get; init; }
    [MaxLength(200)] public string? InterfaceName { get; init; }
    public TransportProtocol? Protocol { get; init; }
    public string? Ip { get; init; }
    [Range(0, 65535)] public int? Port { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From is null != To is null)
            yield return new("Give both from and to, or neither.", [nameof(From), nameof(To)]);
        else if (From >= To)
            yield return new("From must be before to.", [nameof(From)]);
        else if (To - From > TimeSpan.FromDays(MaxDays))
            yield return new($"The period can be up to {MaxDays} days.", [nameof(From)]);

        if (Ip is not null && !IpAddressText.IsValid(Ip))
            yield return new("Enter a full IP address.", [nameof(Ip)]);
    }

    public TrafficFilter ToFilter()
    {
        var to = To?.UtcDateTime ?? DateTime.UtcNow;
        var from = From?.UtcDateTime ?? to.AddMinutes(-Minutes);

        return new TrafficFilter(from, to, CollectorId, InterfaceName, Protocol, Ip, Port);
    }

    /// <summary>
    /// For charts: about 120 points, with the start on a round time so points
    /// do not move between refreshes.
    /// </summary>
    /// <param name="onlyComplete">
    /// Leaves out the bucket that is still filling. Totals of a half-filled
    /// bucket would look like a sudden drop.
    /// </param>
    public (TrafficFilter Filter, int BucketSeconds) ToHistoryFilter(bool onlyComplete = false)
    {
        var filter = ToFilter();
        var wanted = (filter.ToUtc - filter.FromUtc).TotalSeconds / 120;
        var bucket = BucketSizes.FirstOrDefault(size => size >= wanted, BucketSizes[^1]);
        var ticks = TimeSpan.FromSeconds(bucket).Ticks;

        return (filter with
        {
            FromUtc = RoundDown(filter.FromUtc),
            ToUtc = onlyComplete && To is null ? RoundDown(filter.ToUtc) : filter.ToUtc
        }, bucket);

        DateTime RoundDown(DateTime time) => new(time.Ticks / ticks * ticks, DateTimeKind.Utc);
    }
}

public class PageQuery
{
    [Range(1, 100_000)] public int Page { get; init; } = 1;
    [Range(1, 200)] public int PageSize { get; init; } = 25;
    [MaxLength(20)] public string? Sort { get; init; }
    public bool Descending { get; init; } = true;

    public PageRequest ToRequest() => new(Page, PageSize, Sort, Descending);
}
