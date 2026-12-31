using System.Reflection;
using NetworkManagement.Application.Services;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Infrastructure.Monitoring;

namespace NetworkManagement.ArchitectureTests;

/// <summary>
/// Dependencies must point inwards: Infrastructure -> Application -> Domain.
/// The compiler records only references that code really uses.
/// </summary>
public class LayerDependencyTests
{
    private static readonly Assembly Domain = typeof(NetworkPacket).Assembly;
    private static readonly Assembly Application = typeof(PacketAnalyzer).Assembly;
    private static readonly Assembly Infrastructure = typeof(PingDeviceService).Assembly;

    private static IEnumerable<string> References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(reference => reference.Name!);

    [Fact]
    public void Domain_uses_only_the_base_class_library() =>
        References(Domain).Should().OnlyContain(name => name.StartsWith("System."));

    [Fact]
    public void Application_uses_no_project_except_Domain() =>
        References(Application)
            .Where(name => name.StartsWith("NetworkManagement"))
            .Should().Equal("NetworkManagement.Domain");

    [Fact]
    public void Application_does_not_write_to_the_console() =>
        References(Application).Should().NotContain("System.Console");

    [Fact]
    public void Infrastructure_does_not_use_the_app_that_hosts_it() =>
        References(Infrastructure)
            .Where(name => name.StartsWith("NetworkManagement"))
            .Should().BeSubsetOf(["NetworkManagement.Application", "NetworkManagement.Domain"]);
}
