using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Content.Shared.Corvax.MainMenu;
using Content.Shared.Corvax.CCCVars;
using Robust.Shared.Configuration;
using Robust.Shared.Log;
using Robust.Shared.Network;

namespace Content.Server.Corvax.MainMenu;

/// <summary>
///     Answers <see cref="MainMenuStatusRequestEvent"/> by reading the target node's <c>/status</c>
///     endpoint. Keeps arbitrary HTTP access out of the sandboxed client, and merges the results with
///     the well-known SS14 hub so servers without a public status endpoint still show up.
/// </summary>
public sealed partial class MainMenuStatusSystem : EntitySystem
{
    private const string HubServersUrl = "https://hub.playss14.com/api/servers";
    private const string MainMenuName = "CyberLarp MainMenu";

    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(3);

    [Dependency] private IHttpClientHolder _http = default!;
    [Dependency] private IConfigurationManager _configuration = default!;
    [Dependency] private ILogManager _logManager = default!;

    private readonly object _lock = new();
    private JsonObject? _hubCache;
    private DateTimeOffset _hubValidUntil;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<MainMenuStatusRequestEvent>(OnStatusRequest);
    }

    private async void OnStatusRequest(MainMenuStatusRequestEvent request, EntitySessionEventArgs args)
    {
        var (endpoint, payload, online) = await ResolveAsync(request.Address);

        if (!online && _configuration.GetCVar(CCCVars.LobbyServerHubEnabled))
        {
            var hub = await GetHubStatusAsync(request.Address);
            if (hub != null)
            {
                endpoint = HubServersUrl;
                payload = hub.ToJsonString();
                online = true;
            }
        }

        var channel = args.SenderSession.Channel;
        if (!channel.IsConnected)
            return;

        var response = new MainMenuStatusResponseEvent(online, payload, endpoint);
        RaiseNetworkEvent(response, channel);
    }

    private async Task<(string Endpoint, string Payload, bool Online)> ResolveAsync(string address)
    {
        var target = MainMenuStatusAddress.Parse(address);
        if (target == null)
            return (string.Empty, string.Empty, false);

        var (statusUrl, _) = target.Value;

        try
        {
            using var timeout = new CancellationTokenSource(RequestTimeout);
            var json = await _http.Client.GetStringAsync(statusUrl, timeout.Token);
            if (JsonNode.Parse(json) is JsonObject)
                return (statusUrl, json, true);
        }
        catch (Exception exception)
        {
            _logManager.GetSawmill("cyberlarp.mainmenu")
                .Debug($"Main menu status probe failed for {statusUrl}: {exception.Message}");
        }

        return (statusUrl, string.Empty, false);
    }

    private async Task<JsonObject?> GetHubStatusAsync(string address)
    {
        var key = MainMenuStatusAddress.NormalizeKey(address);
        if (key == null)
            return null;

        lock (_lock)
        {
            if (DateTimeOffset.UtcNow < _hubValidUntil)
                return _hubCache?[key]?.DeepClone() as JsonObject;
        }

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var json = await _http.Client.GetStringAsync(HubServersUrl, timeout.Token);
            if (JsonNode.Parse(json) is not JsonArray servers)
                return null;

            var entries = new JsonObject();
            foreach (var server in servers)
            {
                if (server is not JsonObject obj
                    || obj["address"] is not JsonValue addressValue
                    || obj["statusData"] is not JsonObject data)
                {
                    continue;
                }

                var serverKey = MainMenuStatusAddress.NormalizeKey(addressValue.ToString());
                if (serverKey != null)
                    entries[serverKey] = data.DeepClone();
            }

            lock (_lock)
            {
                _hubCache = entries;
                _hubValidUntil = DateTimeOffset.UtcNow + CacheLifetime;
            }

            return entries[key]?.DeepClone() as JsonObject;
        }
        catch (Exception exception)
        {
            _logManager.GetSawmill("cyberlarp.mainmenu")
                .Debug($"Main menu hub lookup failed: {exception.Message}");
            return null;
        }
    }
}

/// <summary>
///     Parses a "host", "host:port", "ss14://host:port" or "udp://host:port" connect address into a
///     status endpoint. Kept free of networking types so both sides of the engine can use it.
/// </summary>
public static class MainMenuStatusAddress
{
    private const int DefaultPort = 1212;

    public static (string StatusUrl, string Key)? Parse(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        var trimmed = address.Trim();
        var scheme = trimmed.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
            trimmed = trimmed[(scheme + 3)..];

        trimmed = trimmed.TrimEnd('/');
        if (trimmed.Length == 0)
            return null;

        var host = trimmed;
        int? port = null;

        if (!trimmed.StartsWith('[') && trimmed.Count(c => c == ':') == 1)
        {
            var lastColon = trimmed.LastIndexOf(':');
            if (int.TryParse(trimmed[(lastColon + 1)..], out var parsed) && parsed is > 0 and <= 65535)
            {
                host = trimmed[..lastColon];
                port = parsed;
            }
        }
        else if (trimmed.StartsWith('[') && trimmed.IndexOf(']') is var close and > 0)
        {
            var after = trimmed[(close + 1)..];
            if (after.StartsWith(':') && int.TryParse(after[1..], out var parsed) && parsed is > 0 and <= 65535)
                port = parsed;
        }

        if (host.Length == 0)
            host = "localhost";

        var key = NormalizeKey(host);
        if (key == null)
            return null;

        // SS14 serves /status on the game port, which defaults to 1212.
        var url = $"http://{host}:{port ?? DefaultPort}/status";

        return (url, port is { } explicitPort ? $"{key}:{explicitPort}" : key);
    }

    public static string? NormalizeKey(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        var trimmed = address.Trim();
        var scheme = trimmed.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
            trimmed = trimmed[(scheme + 3)..];

        return trimmed.TrimEnd('/').ToLowerInvariant();
    }
}
