namespace OrgillS2SVpnMonitor.Models;

public sealed record NetworkEntry(
    string Side,
    string Name,
    string Value,
    string ObjectType);

public sealed class VpnTunnel
{
    public string Id { get; set; } = string.Empty;
    public string TopologyId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string SourceIp { get; set; } = string.Empty;
    public string SourceInterface { get; set; } = string.Empty;
    public string DestinationIp { get; set; } = string.Empty;
    public string DestinationName { get; set; } = string.Empty;
    public bool IsVti { get; set; }
    public string? VtiInterfaceName { get; set; }
    public string? VtiInterfaceIp { get; set; }
    public string InterestingNetworksJson { get; set; } = "[]";
    public string State { get; set; } = "UNKNOWN";
    public DateTimeOffset? LastChangeUtc { get; set; }
    public DateTimeOffset LastPolledUtc { get; set; }
    public bool AlertOnDown { get; set; }
    public DateTimeOffset? LastAlertSentUtc { get; set; }
    public string? LastAlertedState { get; set; }
}

public sealed class AlertContact
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? Name { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool NotifyOnVpnDown { get; set; } = true;
    public bool NotifyOnContainerUpdate { get; set; } = true;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AppStateRecord
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}
