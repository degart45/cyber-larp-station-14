using System.Globalization;
using System.Threading;
using Content.Client.Corvax.MainMenu;
using Content.Shared.Corvax.MainMenu;

namespace Content.Client.MainMenu.UI;

/// <summary>
///     Snapshot of a node's <c>/status</c> payload. See
///     <c>Content.Server/GameTicking/ServerGameTicker.StatusShell.cs</c> for the server fields.
/// </summary>
public sealed record CyberServerStatus(
    bool Online,
    string Name,
    string Map,
    string Mode,
    int Players,
    int MaxPlayers,
    int RoundId,
    TimeSpan RoundTime)
{
    public static readonly CyberServerStatus Offline = new(false, string.Empty, string.Empty, string.Empty, 0, 0, 0, TimeSpan.Zero);

    public static CyberServerStatus Parse(string json)
    {
        var data = YamlDataNode.FromMarkup(json);
        if (data == null)
            return Offline;

        if (data.Get("preset") == null && data.Get("round_id") == null && data.Get("players") == null)
            return Offline;

        var roundTime = TimeSpan.Zero;
        if (DateTimeOffset.TryParse(data.Get("round_start_time"), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var start))
        {
            roundTime = DateTimeOffset.UtcNow - start;
        }

        return new CyberServerStatus(
            true,
            data.Get("name") ?? string.Empty,
            data.Get("map") ?? string.Empty,
            data.Get("preset") ?? string.Empty,
            data.GetInt("players"),
            data.GetInt("soft_max_players"),
            data.GetInt("round_id"),
            roundTime < TimeSpan.Zero ? TimeSpan.Zero : roundTime);
    }
}

/// <summary>
///     Asks the server we are connected to to probe a node's <c>/status</c> endpoint, because the
///     sandboxed client cannot open HTTP connections itself. Responses arrive on the network thread
///     and are published through <see cref="Latest"/> for <see cref="MainMenuControl.FrameUpdate"/>.
/// </summary>
public sealed class CyberStatusPoller
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    private string _pendingAddress = string.Empty;
    private TimeSpan _lastSent = TimeSpan.Zero;

    private CyberServerStatus? _latest;

    /// <summary>Written from the network thread, read from the main thread.</summary>
    public CyberServerStatus? Latest
    {
        get => Interlocked.CompareExchange(ref _latest, null, null);
        private set => Interlocked.Exchange(ref _latest, value);
    }

    /// <summary>Queues a poll of the given connect address, cached for <see cref="PollInterval"/>.</summary>
    public void Request(MainMenuStatusSystem system, string address, TimeSpan realTime)
    {
        if (address == _pendingAddress && realTime - _lastSent < PollInterval && Latest != null)
            return;

        if (!system.TryRequest(address))
            return;

        _pendingAddress = address;
        _lastSent = realTime;
    }

    /// <summary>Registered by the main menu state, which owns the network subscription.</summary>
    public static void HandleResponse(MainMenuStatusResponseEvent message, CyberStatusPoller poller)
    {
        poller.Latest = message.Online ? CyberServerStatus.Parse(message.Payload) : CyberServerStatus.Offline;
    }


    public void Reset()
    {
        Latest = null;
        _lastSent = TimeSpan.Zero;
    }

}

/// <summary>
///     Minimal reader for the flat "key": value JSON payload of <c>/status</c>. The client sandbox
///     does not expose <c>System.Text.Json</c>, so the handful of fields we need are picked out by hand.
/// </summary>
internal sealed class YamlDataNode
{
    private readonly Dictionary<string, string> _values = new();

    public static YamlDataNode? FromMarkup(string json)
    {
        var node = new YamlDataNode();
        var i = 0;

        while (i < json.Length)
        {
            // Find the next quoted key.
            i = json.IndexOf('"', i);
            if (i < 0)
                break;

            var keyEnd = FindStringEnd(json, i);
            if (keyEnd < 0)
                return null;

            var key = Unescape(json[(i + 1)..keyEnd]);
            i = keyEnd + 1;

            while (i < json.Length && char.IsWhiteSpace(json[i]))
                i++;

            if (i >= json.Length || json[i] != ':')
                continue;

            i++;
            while (i < json.Length && char.IsWhiteSpace(json[i]))
                i++;

            if (i >= json.Length)
                break;

            if (json[i] == '"')
            {
                var valueEnd = FindStringEnd(json, i);
                if (valueEnd < 0)
                    return null;

                node._values[key] = Unescape(json[(i + 1)..valueEnd]);
                i = valueEnd + 1;
            }
            else
            {
                var start = i;
                while (i < json.Length && json[i] is not (',' or '}' or ']'))
                    i++;

                node._values[key] = json[start..i].Trim();
            }
        }

        return node;
    }

    public string? Get(string key)
    {
        return _values.TryGetValue(key, out var value) ? value : null;
    }

    public int GetInt(string key)
    {
        return int.TryParse(Get(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    private static int FindStringEnd(string json, int start)
    {
        for (var j = start + 1; j < json.Length; j++)
        {
            if (json[j] == '\\')
            {
                j++;
                continue;
            }

            if (json[j] == '"')
                return j;
        }

        return -1;
    }

    private static string Unescape(string value)
    {
        if (!value.Contains('\\'))
            return value;

        return value
            .Replace("\\\"", "\"")
            .Replace("\\\\", "\\")
            .Replace("\\/", "/")
            .Replace("\\n", " ")
            .Replace("\\t", " ");
    }
}
