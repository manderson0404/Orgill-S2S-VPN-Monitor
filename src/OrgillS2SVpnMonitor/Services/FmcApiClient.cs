using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.Options;
using OrgillS2SVpnMonitor.Models;
using OrgillS2SVpnMonitor.Options;

namespace OrgillS2SVpnMonitor.Services;

public sealed class FmcApiClient(
    HttpClient httpClient,
    IOptions<FmcOptions> options,
    ILogger<FmcApiClient> logger)
{
    private readonly FmcOptions _options = options.Value;
    private readonly SemaphoreSlim _authLock = new(1, 1);
    private string? _accessToken;
    private string? _domainUuid;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.BaseUrl) &&
        !string.IsNullOrWhiteSpace(_options.Username) &&
        !string.IsNullOrWhiteSpace(_options.Password);

    public async Task<List<FmcTunnelStatusItem>> GetTunnelStatusesAsync(CancellationToken ct)
    {
        var domain = await EnsureAuthenticatedAsync(ct);
        var url = $"/api/fmc_config/v1/domain/{domain}/health/tunnelstatuses?expanded=true&limit=100";
        return await GetAllPagesAsync<FmcTunnelStatusItem>(url, ct);
    }

    public async Task<List<FmcEndpointItem>> GetTopologyEndpointsAsync(string topologyId, CancellationToken ct)
    {
        var domain = await EnsureAuthenticatedAsync(ct);
        var url = $"/api/fmc_config/v1/domain/{domain}/policy/ftds2svpns/{topologyId}/endpoints?expanded=true&limit=50";
        return await GetAllPagesAsync<FmcEndpointItem>(url, ct);
    }

    public async Task<List<FmcStaticRouteItem>> GetDeviceStaticRoutesAsync(string deviceId, CancellationToken ct)
    {
        var domain = await EnsureAuthenticatedAsync(ct);
        var url = $"/api/fmc_config/v1/domain/{domain}/devices/devicerecords/{deviceId}/routing/ipv4staticroutes?expanded=true&limit=100";
        return await GetAllPagesAsync<FmcStaticRouteItem>(url, ct);
    }

    public async Task<List<NetworkEntry>> ResolveNetworkEntriesAsync(
        string side,
        IEnumerable<FmcRef> refs,
        Dictionary<string, List<string>> objectCache,
        CancellationToken ct)
    {
        var results = new List<NetworkEntry>();
        foreach (var item in refs)
        {
            var values = await ResolveSingleObjectAsync(item.Type, item.Id, item.Name, objectCache, ct);
            var formatted = values.Count > 0 ? string.Join(", ", values) : item.Name;
            results.Add(new NetworkEntry(side, item.Name, formatted, item.Type));
        }

        return results;
    }

    private async Task<List<string>> ResolveSingleObjectAsync(
        string type,
        string id,
        string fallbackName,
        Dictionary<string, List<string>> cache,
        CancellationToken ct)
    {
        var cacheKey = $"{type}:{id}";
        if (cache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        var domain = await EnsureAuthenticatedAsync(ct);
        var endpoint = type switch
        {
            "Network" => $"/api/fmc_config/v1/domain/{domain}/object/networks/{id}",
            "Host" => $"/api/fmc_config/v1/domain/{domain}/object/hosts/{id}",
            "Range" => $"/api/fmc_config/v1/domain/{domain}/object/ranges/{id}",
            "NetworkGroup" => $"/api/fmc_config/v1/domain/{domain}/object/networkgroups/{id}",
            _ => null
        };

        if (endpoint is null)
        {
            var fallback = new List<string> { fallbackName };
            cache[cacheKey] = fallback;
            return fallback;
        }

        try
        {
            var obj = await GetJsonAsync<FmcNetworkObject>(endpoint, ct);
            var values = new List<string>();

            if (!string.IsNullOrWhiteSpace(obj?.Value))
            {
                values.Add(obj.Value);
            }

            if (obj?.Literals is { Count: > 0 })
            {
                values.AddRange(obj.Literals
                    .Where(l => !string.IsNullOrWhiteSpace(l.Value))
                    .Select(l => l.Value));
            }

            if (obj?.Objects is { Count: > 0 })
            {
                foreach (var child in obj.Objects)
                {
                    var childValues = await ResolveSingleObjectAsync(child.Type, child.Id, child.Name, cache, ct);
                    values.AddRange(childValues);
                }
            }

            if (values.Count == 0)
            {
                values.Add(fallbackName);
            }

            cache[cacheKey] = values;
            return values;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to resolve FMC object {Type}/{Id} ({Name})", type, id, fallbackName);
            var fallback = new List<string> { fallbackName };
            cache[cacheKey] = fallback;
            return fallback;
        }
    }

    private async Task<List<T>> GetAllPagesAsync<T>(string initialUrl, CancellationToken ct)
    {
        var items = new List<T>();
        string? nextUrl = initialUrl;

        while (!string.IsNullOrWhiteSpace(nextUrl))
        {
            var page = await GetJsonAsync<FmcPagedResponse<T>>(nextUrl, ct);
            if (page?.Items is { Count: > 0 })
            {
                items.AddRange(page.Items);
            }

            var rawNext = page?.Paging?.Next?.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(rawNext))
            {
                nextUrl = null;
            }
            else if (Uri.TryCreate(rawNext, UriKind.Absolute, out var absUri))
            {
                nextUrl = absUri.PathAndQuery;
            }
            else
            {
                nextUrl = rawNext;
            }
        }

        return items;
    }

    private async Task<T?> GetJsonAsync<T>(string relativeUrl, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var token = await EnsureTokenAsync(forceRefresh: attempt > 0, ct);
            using var request = new HttpRequestMessage(HttpMethod.Get, relativeUrl);
            request.Headers.Add("X-auth-access-token", token);

            using var response = await httpClient.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
            {
                logger.LogInformation("FMC token expired; refreshing token.");
                continue;
            }

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct);
        }

        return default;
    }

    private async Task<string> EnsureAuthenticatedAsync(CancellationToken ct)
    {
        await EnsureTokenAsync(forceRefresh: false, ct);
        return _domainUuid ?? throw new InvalidOperationException("FMC Domain UUID is not available.");
    }

    private async Task<string> EnsureTokenAsync(bool forceRefresh, CancellationToken ct)
    {
        if (!forceRefresh && !string.IsNullOrWhiteSpace(_accessToken))
        {
            return _accessToken;
        }

        await _authLock.WaitAsync(ct);
        try
        {
            if (!forceRefresh && !string.IsNullOrWhiteSpace(_accessToken))
            {
                return _accessToken;
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/fmc_platform/v1/auth/generatetoken");
            var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.Username}:{_options.Password}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

            using var response = await httpClient.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            if (!response.Headers.TryGetValues("X-auth-access-token", out var tokenValues))
            {
                throw new InvalidOperationException("FMC auth response did not include X-auth-access-token header.");
            }

            _accessToken = tokenValues.First();

            if (!string.IsNullOrWhiteSpace(_options.DomainUuid))
            {
                _domainUuid = _options.DomainUuid;
            }
            else if (response.Headers.TryGetValues("DOMAIN_UUID", out var domainValues))
            {
                _domainUuid = domainValues.First();
            }

            return _accessToken;
        }
        finally
        {
            _authLock.Release();
        }
    }
}
