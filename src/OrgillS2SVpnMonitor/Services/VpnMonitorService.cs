using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OrgillS2SVpnMonitor.Data;
using OrgillS2SVpnMonitor.Models;
using OrgillS2SVpnMonitor.Options;

namespace OrgillS2SVpnMonitor.Services;

public sealed class VpnMonitorService(
    IDbContextFactory<AppDbContext> dbFactory,
    FmcApiClient fmcClient,
    EmailAlertService emailService,
    IOptions<FmcOptions> fmcOptions,
    ILogger<VpnMonitorService> logger) : BackgroundService
{
    private const string BuildVersionKey = "LastSeenBuildVersion";
    private readonly FmcOptions _fmcOptions = fmcOptions.Value;
    private readonly SemaphoreSlim _pollLock = new(1, 1);

    public event Action? OnDataUpdated;
    public DateTimeOffset? LastPollUtc { get; private set; }
    public string? LastError { get; private set; }
    public bool IsPolling { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await InitializeDatabaseAndNotifyUpdateAsync(stoppingToken);

        var interval = TimeSpan.FromSeconds(Math.Max(30, _fmcOptions.PollIntervalSeconds));
        using var timer = new PeriodicTimer(interval);

        await PollNowAsync(stoppingToken);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await PollNowAsync(stoppingToken);
        }
    }

    public async Task PollNowAsync(CancellationToken ct = default)
    {
        if (!await _pollLock.WaitAsync(0, ct))
        {
            return;
        }

        IsPolling = true;
        OnDataUpdated?.Invoke();

        try
        {
            if (!fmcClient.IsConfigured)
            {
                LastError = "FMC credentials are not configured. Set Fmc__BaseUrl, Fmc__Username, and Fmc__Password in .env.";
                return;
            }

            var statuses = await fmcClient.GetTunnelStatusesAsync(ct);
            var objectCache = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var routesByDevice = new Dictionary<string, List<FmcStaticRouteItem>>(StringComparer.OrdinalIgnoreCase);

            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var existingTunnels = await db.VpnTunnels.ToDictionaryAsync(t => t.Id, ct);
            var contacts = await db.AlertContacts
                .Where(c => c.IsEnabled && c.NotifyOnVpnDown)
                .ToListAsync(ct);

            var now = DateTimeOffset.UtcNow;

            foreach (var status in statuses)
            {
                var topologyId = status.VpnTopology?.Id ?? status.Id;
                var tunnelId = $"{status.PeerB?.Device?.Id ?? "unknown"}:{topologyId}";
                var isVti = status.PeerB?.VtiInterface is not null;

                var networks = new List<NetworkEntry>();
                if (isVti && status.PeerB?.Device?.Id is { Length: > 0 } devId && status.PeerB.VtiInterface is not null)
                {
                    if (!routesByDevice.TryGetValue(devId, out var deviceRoutes))
                    {
                        deviceRoutes = await fmcClient.GetDeviceStaticRoutesAsync(devId, ct);
                        routesByDevice[devId] = deviceRoutes;
                    }

                    var vtiRoutes = deviceRoutes
                        .Where(r => string.Equals(r.InterfaceName, status.PeerB.VtiInterface.Name, StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    foreach (var route in vtiRoutes)
                    {
                        if (route.SelectedNetworks is { Count: > 0 })
                        {
                            networks.AddRange(await fmcClient.ResolveNetworkEntriesAsync("VTI Route", route.SelectedNetworks, objectCache, ct));
                        }
                    }

                    if (networks.Count == 0)
                    {
                        networks.Add(new NetworkEntry("VTI", status.PeerB.VtiInterface.Name, "Dynamic / BGP routed (no static routes)", "VTI"));
                    }
                }
                else if (!string.IsNullOrWhiteSpace(topologyId))
                {
                    try
                    {
                        var endpoints = await fmcClient.GetTopologyEndpointsAsync(topologyId, ct);
                        foreach (var ep in endpoints)
                        {
                            var side = ep.Extranet ? "Remote" : "Local";
                            if (ep.ProtectedNetworks?.Networks is { Count: > 0 })
                            {
                                networks.AddRange(await fmcClient.ResolveNetworkEntriesAsync(side, ep.ProtectedNetworks.Networks, objectCache, ct));
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Could not fetch endpoints for topology {TopologyId}", topologyId);
                    }
                }

                DateTimeOffset? lastChangeUtc = status.LastChange > 0
                    ? DateTimeOffset.FromUnixTimeSeconds(status.LastChange)
                    : null;

                if (!existingTunnels.TryGetValue(tunnelId, out var entity))
                {
                    entity = new VpnTunnel { Id = tunnelId };
                    db.VpnTunnels.Add(entity);
                    existingTunnels[tunnelId] = entity;
                }

                entity.TopologyId = topologyId;
                entity.Name = status.VpnTopology?.Name ?? status.PeerA?.Device?.Name ?? tunnelId;
                entity.DeviceId = status.PeerB?.Device?.Id ?? string.Empty;
                entity.DeviceName = status.PeerB?.Device?.Name ?? string.Empty;
                entity.SourceIp = status.PeerB?.IpAddresses?.V4?.FirstOrDefault() ?? status.PeerB?.VpnInterface?.IpAddress ?? string.Empty;
                entity.SourceInterface = status.PeerB?.VpnInterface?.Name ?? string.Empty;
                entity.DestinationIp = status.PeerA?.IpAddresses?.V4?.FirstOrDefault() ?? status.PeerA?.VpnInterface?.IpAddress ?? string.Empty;
                entity.DestinationName = status.PeerA?.Device?.Name ?? string.Empty;
                entity.IsVti = isVti;
                entity.VtiInterfaceName = status.PeerB?.VtiInterface?.Name;
                entity.VtiInterfaceIp = status.PeerB?.VtiInterface?.IpAddress;
                entity.InterestingNetworksJson = JsonSerializer.Serialize(networks);
                entity.State = status.State;
                entity.LastChangeUtc = lastChangeUtc;
                entity.LastPolledUtc = now;

                if (entity.AlertOnDown && contacts.Count > 0)
                {
                    if (string.Equals(entity.State, "TUNNEL_DOWN", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(entity.LastAlertedState, "TUNNEL_DOWN", StringComparison.OrdinalIgnoreCase))
                    {
                        await emailService.SendVpnDownAlertAsync(entity, contacts, ct);
                        entity.LastAlertedState = "TUNNEL_DOWN";
                        entity.LastAlertSentUtc = now;
                    }
                    else if (string.Equals(entity.State, "TUNNEL_UP", StringComparison.OrdinalIgnoreCase) &&
                             string.Equals(entity.LastAlertedState, "TUNNEL_DOWN", StringComparison.OrdinalIgnoreCase))
                    {
                        await emailService.SendVpnRecoveredAlertAsync(entity, contacts, ct);
                        entity.LastAlertedState = "TUNNEL_UP";
                        entity.LastAlertSentUtc = now;
                    }
                }
            }

            await db.SaveChangesAsync(ct);
            LastPollUtc = now;
            LastError = null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error polling FMC VPN statuses");
            LastError = ex.Message;
        }
        finally
        {
            IsPolling = false;
            _pollLock.Release();
            OnDataUpdated?.Invoke();
        }
    }

    private async Task InitializeDatabaseAndNotifyUpdateAsync(CancellationToken ct)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            await db.Database.EnsureCreatedAsync(ct);

            var currentVersion = Environment.GetEnvironmentVariable("BUILD_VERSION")
                ?? Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? "1.0.0";

            var changeSummary = Environment.GetEnvironmentVariable("BUILD_CHANGES");

            var state = await db.AppStates.FindAsync([BuildVersionKey], ct);
            if (state is null)
            {
                db.AppStates.Add(new AppStateRecord
                {
                    Key = BuildVersionKey,
                    Value = currentVersion,
                    UpdatedUtc = DateTimeOffset.UtcNow
                });
                await db.SaveChangesAsync(ct);
            }
            else if (!string.Equals(state.Value, currentVersion, StringComparison.OrdinalIgnoreCase))
            {
                var previous = state.Value;
                state.Value = currentVersion;
                state.UpdatedUtc = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct);

                var contacts = await db.AlertContacts
                    .Where(c => c.IsEnabled && c.NotifyOnContainerUpdate)
                    .ToListAsync(ct);

                if (contacts.Count > 0)
                {
                    await emailService.SendContainerUpdatedAsync(previous, currentVersion, changeSummary, contacts, ct);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed during startup database initialization / update check.");
        }
    }
}
