using NetworkManagement.Application.Contracts;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.UnitTests;

public class ConnectionBuilderTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static FlowRecord Flow(
        string from, int fromPort, string to, int toPort, long bytes, int syn = 0, int fin = 0, int second = 0) =>
        new(from, to, fromPort, toPort, TransportProtocol.Tcp, true, 1, bytes, syn, fin, 0,
            Now.AddSeconds(second), Now.AddSeconds(second + 1));

    [Fact]
    public void Two_directions_become_one_connection()
    {
        var connection = ConnectionBuilder.Build(7, [
            Flow("10.0.0.1", 443, "10.0.0.2", 50000, 900),
            Flow("10.0.0.2", 50000, "10.0.0.1", 443, 100, syn: 1)
        ]).Should().ContainSingle().Subject;

        (connection.ClientIp, connection.ServerIp, connection.ServerPort).Should().Be(("10.0.0.2", "10.0.0.1", 443));
        (connection.BytesToServer, connection.BytesToClient).Should().Be((100, 900));
        connection.State.Should().Be(ConnectionState.Active);
    }

    [Fact]
    public void The_sender_of_the_syn_is_the_client_even_with_a_lower_port()
    {
        var connection = ConnectionBuilder.Build(1, [Flow("10.0.0.9", 1000, "10.0.0.1", 8443, 60, syn: 1)]).Single();

        connection.ClientIp.Should().Be("10.0.0.9");
        connection.State.Should().Be(ConnectionState.Attempted);
    }

    [Fact]
    public void Later_windows_add_to_the_same_connection()
    {
        var first = ConnectionBuilder.Build(1, [Flow("10.0.0.2", 50000, "10.0.0.1", 443, 100, syn: 1)]).Single();
        var reply = ConnectionBuilder.Build(1, [Flow("10.0.0.1", 443, "10.0.0.2", 50000, 900, second: 5)]).Single();
        var end = ConnectionBuilder.Build(1, [Flow("10.0.0.2", 50000, "10.0.0.1", 443, 50, fin: 1, second: 10)]).Single();

        ConnectionBuilder.Merge(first, reply);
        first.State.Should().Be(ConnectionState.Active);
        ConnectionBuilder.Merge(first, end);

        first.State.Should().Be(ConnectionState.Closed);
        (first.BytesToServer, first.BytesToClient, first.Packets).Should().Be((150, 900, 3));
        first.LastSeenUtc.Should().Be(Now.AddSeconds(11));
    }

    [Theory]
    [InlineData(1_000_000, 1000, 8_000_000)]
    [InlineData(1_000_000, 5000, 1_600_000)]
    [InlineData(1_000_000, 0, 0)]
    public void Bandwidth_uses_the_measured_time(long bytes, double ms, double expected) =>
        BandwidthCalculator.BitsPerSecond(bytes, ms).Should().Be(expected);
}
