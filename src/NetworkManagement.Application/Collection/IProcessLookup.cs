using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.Collection;

/// <summary>Finds the program that uses a local port on this computer.</summary>
public interface IProcessLookup
{
    /// <summary>Reads the current ports. Short-lived ones are remembered for a while.</summary>
    void Refresh();

    /// <returns>Null when the operating system does not tell.</returns>
    string? Find(TransportProtocol protocol, int localPort);
}
