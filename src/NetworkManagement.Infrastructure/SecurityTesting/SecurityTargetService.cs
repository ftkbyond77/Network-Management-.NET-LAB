using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using DnsClient;
using DnsClient.Protocol;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.SecurityTesting;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Domain.Exceptions;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.Infrastructure.SecurityTesting;

/// <summary>Targets from the settings and those that people added, with the proof of ownership.</summary>
public class SecurityTargetService(
    PlatformDbContext db, IEnumerable<INetworkTest> tests, ILookupClient dns, IOptions<SecurityTestingOptions> options)
    : ISecurityTargetService
{
    private const string DnsLabel = "_netmgmt-challenge";
    private const string FilePath = "/.well-known/netmgmt-verification.txt";
    private const int MaxTargets = 200;

    public async Task<List<TargetView>> GetAllAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled) return [];

        var added = await db.SecurityTargets.AsNoTracking().OrderBy(t => t.Name).ToListAsync(cancellationToken);
        return options.Value.Targets.Select(BuiltIn).Concat(added.Select(Added)).Select(ToView).ToList();
    }

    public async Task<KnownTarget?> FindAsync(string name, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled) return null;
        if (options.Value.Targets.Find(t => t.Name == name) is { } builtIn) return BuiltIn(builtIn);

        return await db.SecurityTargets.AsNoTracking().FirstOrDefaultAsync(t => t.Name == name, cancellationToken) is { } added
            ? Added(added)
            : null;
    }

    public async Task<TargetView> CreateAsync(
        CreateTargetRequest request, string userName, bool isAdmin, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var host = request.Host.Trim().ToLowerInvariant();

        if (await FindAsync(name, cancellationToken) is not null)
            throw new ConflictException($"There is already a target with the name {name}.");
        if (await db.SecurityTargets.CountAsync(cancellationToken) >= MaxTargets)
            throw new ConflictException($"There can be up to {MaxTargets} targets. Delete some first.");

        var scope = await FindScopeAsync(host, cancellationToken);

        if (scope == TargetScope.Private && !isAdmin)
            throw new ConflictException("Only an administrator may add an address of a private network.");
        if (scope == TargetScope.Private && !request.HasPermission)
            throw new ConflictException("Confirm that you own this computer or may test it.");

        var ports = request.Ports.Count > 0 ? request.Ports.Distinct().ToList() : [443, 80];
        var target = new SecurityTarget
        {
            Name = name,
            Host = host,
            Ports = ports,
            HttpUrl = string.IsNullOrWhiteSpace(request.HttpUrl) ? DefaultUrl(host, ports) : request.HttpUrl.Trim(),
            DownloadUrl = string.IsNullOrWhiteSpace(request.DownloadUrl) ? null : request.DownloadUrl.Trim(),
            Scope = scope,
            VerificationToken = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)),
            VerifiedUtc = scope == TargetScope.Private ? DateTime.UtcNow : null,
            CreatedBy = userName,
            CreatedUtc = DateTime.UtcNow
        };
        db.SecurityTargets.Add(target);
        await db.SaveChangesAsync(cancellationToken);

        return ToView(Added(target));
    }

    public async Task<TargetView> VerifyAsync(int id, VerificationMethod method, CancellationToken cancellationToken)
    {
        var stored = await FindStoredAsync(id, cancellationToken);
        if (stored.Scope != TargetScope.Public)
            throw new ConflictException("This target needs no proof.");

        var target = Added(stored);
        var proof = CreateProof(target);
        var problem = method == VerificationMethod.DnsRecord
            ? await CheckDnsAsync(proof, cancellationToken)
            : await CheckFileAsync(target, proof, cancellationToken);

        if (problem is not null)
            throw new ConflictException(problem);

        stored.VerifiedUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ToView(Added(stored));
    }

    public async Task<string> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var target = await FindStoredAsync(id, cancellationToken);
        db.SecurityTargets.Remove(target);
        await db.SaveChangesAsync(cancellationToken);
        return target.Name;
    }

    private async Task<TargetScope> FindScopeAsync(string host, CancellationToken cancellationToken)
    {
        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        }
        catch (SocketException)
        {
            throw new ConflictException($"The name {host} was not found. Check the spelling.");
        }

        var scopes = addresses.Select(a => AddressPolicy.Classify(a, options.Value)).Distinct().ToList();
        return scopes is [{ } scope]
            ? scope
            : throw new ConflictException($"{host} leads to an address that must not be tested, such as this server itself.");
    }

    private async Task<string?> CheckDnsAsync(OwnershipProof proof, CancellationToken cancellationToken)
    {
        var answer = await dns.QueryAsync(proof.DnsName, QueryType.TXT, cancellationToken: cancellationToken);
        var found = answer.Answers.OfType<TxtRecord>().Any(r => string.Concat(r.Text) == proof.DnsValue);

        return found ? null
            : $"The DNS record was not found yet. Create a TXT record for {proof.DnsName}. New records can take some minutes to appear.";
    }

    private async Task<string?> CheckFileAsync(KnownTarget target, OwnershipProof proof, CancellationToken cancellationToken)
    {
        try
        {
            var address = await AddressPolicy.ResolveAsync(target, options.Value, cancellationToken);
            using var http = ProbeTools.CreateHttpClient(address);
            using var response = await http.GetAsync(proof.FileUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            if (!response.IsSuccessStatusCode)
                return $"{proof.FileUrl} answered with HTTP {(int)response.StatusCode}.";

            // The token is short. Anything after it does not have to be read.
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            var buffer = new byte[256];
            var length = await body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);

            return Encoding.UTF8.GetString(buffer, 0, length).Trim() == proof.FileContent
                ? null
                : $"{proof.FileUrl} exists, but does not contain the expected text.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TestFailedException
                                   && !cancellationToken.IsCancellationRequested)
        {
            return $"{proof.FileUrl} could not be read: {ex.InnerException?.Message ?? ex.Message}";
        }
    }

    private async Task<SecurityTarget> FindStoredAsync(int id, CancellationToken cancellationToken) =>
        await db.SecurityTargets.FindAsync([id], cancellationToken) ?? throw new NotFoundException("Target not found.");

    private static KnownTarget BuiltIn(TestTarget target) => new(target, null, TargetScope.BuiltIn, null, "");

    private static KnownTarget Added(SecurityTarget t) => new(
        new TestTarget
        {
            Name = t.Name,
            Description = t.Scope == TargetScope.Public ? "Public address" : "Private network",
            Host = t.Host,
            Ports = t.Ports,
            HttpUrl = t.HttpUrl,
            DownloadUrl = t.DownloadUrl
        },
        t.Id, t.Scope, t.VerifiedUtc, t.VerificationToken);

    private TargetView ToView(KnownTarget known)
    {
        var target = known.Target;
        var usable = tests.Where(t => t.IsAvailableFor(target)).OrderBy(t => t.Type).ToLookup(t => known.IsVerified || !t.NeedsPermission, t => t.Type);

        return new TargetView(
            known.Id, target.Name, target.Description, target.Host, target.Ports, known.Scope,
            known.IsVerified, known.VerifiedUtc, usable[true].ToList(), usable[false].ToList(),
            known.Scope == TargetScope.Public ? CreateProof(known) : null);
    }

    private static OwnershipProof CreateProof(KnownTarget target) => new(
        $"{DnsLabel}.{target.Target.Host}", $"netmgmt={target.Token}",
        $"https://{UrlHost(target.Target.Host)}{FilePath}", target.Token);

    private static string? DefaultUrl(string host, List<int> ports) =>
        ports.Contains(443) ? $"https://{UrlHost(host)}/"
        : ports.Contains(80) ? $"http://{UrlHost(host)}/"
        : null;

    private static string UrlHost(string host) => host.Contains(':') ? $"[{host}]" : host;
}
