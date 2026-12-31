namespace NetworkManagement.Domain.Enums;

public enum DeviceStatus
{
    /// <summary>Not checked yet.</summary>
    Unknown,

    /// <summary>The device answered.</summary>
    Online,

    /// <summary>No answer. The device may be off, or a firewall may be blocking the check.</summary>
    Offline,

    /// <summary>The check itself failed, so nothing is known about the device.</summary>
    Error
}
