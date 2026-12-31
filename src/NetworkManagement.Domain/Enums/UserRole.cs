namespace NetworkManagement.Domain.Enums;

public enum UserRole
{
    /// <summary>Can look at everything except users and the audit log.</summary>
    Viewer,

    /// <summary>Can also control collectors, manage devices, handle anomalies and run tests.</summary>
    Operator,

    /// <summary>Can also manage users and read the audit log.</summary>
    Admin
}
