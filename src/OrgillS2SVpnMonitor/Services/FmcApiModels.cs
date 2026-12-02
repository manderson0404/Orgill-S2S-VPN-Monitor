using System.Text.Json.Serialization;

namespace OrgillS2SVpnMonitor.Services;

public sealed class FmcPagedResponse<T>
{
    [JsonPropertyName("items")]
    public List<T> Items { get; set; } = [];

    [JsonPropertyName("paging")]
    public FmcPaging? Paging { get; set; }
}

public sealed class FmcPaging
{
    [JsonPropertyName("offset")]
    public int Offset { get; set; }

    [JsonPropertyName("limit")]
    public int Limit { get; set; }

    [JsonPropertyName("count")]
    public int Count { get; set; }

    [JsonPropertyName("pages")]
    public int Pages { get; set; }

    [JsonPropertyName("next")]
    public List<string>? Next { get; set; }
}

public sealed class FmcTunnelStatusItem
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("state")]
    public string State { get; set; } = "UNKNOWN";

    [JsonPropertyName("lastChange")]
    public long LastChange { get; set; }

    [JsonPropertyName("vpnTopology")]
    public FmcVpnTopologyRef? VpnTopology { get; set; }

    [JsonPropertyName("peerA")]
    public FmcTunnelPeer? PeerA { get; set; }

    [JsonPropertyName("peerB")]
    public FmcTunnelPeer? PeerB { get; set; }
}

public sealed class FmcVpnTopologyRef
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("routeBased")]
    public bool RouteBased { get; set; }
}

public sealed class FmcTunnelPeer
{
    [JsonPropertyName("peerType")]
    public string PeerType { get; set; } = string.Empty;

    [JsonPropertyName("ipAddresses")]
    public FmcIpAddresses? IpAddresses { get; set; }

    [JsonPropertyName("vpnInterface")]
    public FmcVpnInterface? VpnInterface { get; set; }

    [JsonPropertyName("vtiInterface")]
    public FmcVpnInterface? VtiInterface { get; set; }

    [JsonPropertyName("device")]
    public FmcPeerDevice? Device { get; set; }
}

public sealed class FmcIpAddresses
{
    [JsonPropertyName("v4")]
    public List<string>? V4 { get; set; }
}

public sealed class FmcVpnInterface
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("ipAddress")]
    public string IpAddress { get; set; } = string.Empty;

    [JsonPropertyName("interfaceType")]
    public string InterfaceType { get; set; } = string.Empty;
}

public sealed class FmcPeerDevice
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

public sealed class FmcEndpointItem
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("extranet")]
    public bool Extranet { get; set; }

    [JsonPropertyName("extranetInfo")]
    public FmcExtranetInfo? ExtranetInfo { get; set; }

    [JsonPropertyName("device")]
    public FmcRef? Device { get; set; }

    [JsonPropertyName("protectedNetworks")]
    public FmcProtectedNetworks? ProtectedNetworks { get; set; }
}

public sealed class FmcExtranetInfo
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("ipAddress")]
    public string IpAddress { get; set; } = string.Empty;
}

public sealed class FmcProtectedNetworks
{
    [JsonPropertyName("networks")]
    public List<FmcRef>? Networks { get; set; }
}

public sealed class FmcRef
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;
}

public sealed class FmcStaticRouteItem
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("interfaceName")]
    public string InterfaceName { get; set; } = string.Empty;

    [JsonPropertyName("selectedNetworks")]
    public List<FmcRef>? SelectedNetworks { get; set; }
}

public sealed class FmcNetworkObject
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("value")]
    public string? Value { get; set; }

    [JsonPropertyName("objects")]
    public List<FmcRef>? Objects { get; set; }

    [JsonPropertyName("literals")]
    public List<FmcNetworkLiteral>? Literals { get; set; }
}

public sealed class FmcNetworkLiteral
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("value")]
    public string Value { get; set; } = string.Empty;
}
