using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Planetarium.Docker;

/// <summary>
/// Counts the user accounts in a Foundry server's running world (GM included), the way Foundry's own
/// join page learns them: the "getJoinData" request over its socket.io connection, which needs no
/// sign-in. Only the count is kept. /api/status has the connected count but not the total.
/// </summary>
/// <remarks>
/// Every page visit creates a Foundry session that lives 24 hours, so one session per server is kept
/// and reused, and the count is cached for a minute. Foundry 13 takes the session from the "session"
/// query parameter, Foundry 14 from the cookie: both are sent.
/// </remarks>
public sealed class FoundryUserAccounts(IHttpClientFactory httpFactory, IOptions<DockerOptions> options)
{
    public const string HttpClientName = "foundry-join";

    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, string> sessions = new();
    private readonly ConcurrentDictionary<string, (int Count, DateTime ReadUtc)> counts = new();

    /// <summary>The number of user accounts in the running world, or null if it can't be read. Never throws.</summary>
    public async Task<int?> CountAsync(Uri baseAddress, string world, CancellationToken ct)
    {
        var key = $"{baseAddress}|{world}";
        if (counts.TryGetValue(key, out var cached) && DateTime.UtcNow - cached.ReadUtc < CacheFor)
        {
            return cached.Count;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(options.Value.StatusTimeout * 2);
        try
        {
            // A second try with a new session if Foundry has forgotten the kept one (e.g. after a restart).
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var session = sessions.TryGetValue(baseAddress.ToString(), out var kept) ? kept : await NewSessionAsync(baseAddress, timeout.Token);
                if (session is null)
                {
                    return null;
                }

                var count = await AskAsync(baseAddress, session, timeout.Token);
                if (count is not null)
                {
                    sessions[baseAddress.ToString()] = session;
                    counts[key] = (count.Value, DateTime.UtcNow);
                    return count;
                }

                sessions.TryRemove(baseAddress.ToString(), out _);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or HttpRequestException or OperationCanceledException or JsonException)
        {
            // Not answering the socket (old version, proxy, timeout): the total stays unknown.
        }

        return null;
    }

    /// <summary>Visits /join for a session cookie, like a browser would.</summary>
    private async Task<string?> NewSessionAsync(Uri baseAddress, CancellationToken ct)
    {
        var http = httpFactory.CreateClient(HttpClientName);
        using var response = await http.GetAsync(new Uri(baseAddress, "join"), ct);
        return response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.Where(c => c.StartsWith("session=", StringComparison.Ordinal))
                .Select(c => c["session=".Length..].Split(';')[0])
                .FirstOrDefault()
            : null;
    }

    /// <summary>The count, or null when Foundry doesn't know the session.</summary>
    private static async Task<int?> AskAsync(Uri baseAddress, string session, CancellationToken ct)
    {
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Cookie", $"session={session}");
        // Foundry 14 refuses sockets from other origins.
        socket.Options.SetRequestHeader("Origin", baseAddress.GetLeftPart(UriPartial.Authority));
        var url = new UriBuilder(baseAddress)
        {
            Scheme = baseAddress.Scheme == "https" ? "wss" : "ws",
            Path = "socket.io/",
            Query = $"EIO=4&transport=websocket&session={Uri.EscapeDataString(session)}",
        }.Uri;
        await socket.ConnectAsync(url, ct);

        // Engine.IO open ("0{...}"), then join the default namespace ("40").
        await ReceiveAsync(socket, ct);
        await SendAsync(socket, "40", ct);
        await SendAsync(socket, "420[\"getJoinData\"]", ct);

        while (socket.State == WebSocketState.Open)
        {
            var message = await ReceiveAsync(socket, ct);
            if (message == "2")
            {
                await SendAsync(socket, "3", ct); // ping, pong
            }
            else if (message.StartsWith("42[\"session\",null", StringComparison.Ordinal))
            {
                return null;
            }
            else if (message.StartsWith("430", StringComparison.Ordinal))
            {
                using var reply = JsonDocument.Parse(message[3..]);
                var data = reply.RootElement[0];
                var count = data.TryGetProperty("users", out var users) && users.ValueKind == JsonValueKind.Array
                    ? users.GetArrayLength()
                    : (int?)null;
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                return count;
            }
        }

        return null;
    }

    private static Task SendAsync(ClientWebSocket socket, string text, CancellationToken ct) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, endOfMessage: true, ct);

    private static async Task<string> ReceiveAsync(ClientWebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[16 * 1024];
        using var text = new MemoryStream();
        WebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(buffer, ct);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return "";
            }

            text.Write(buffer, 0, result.Count);
        }
        while (!result.EndOfMessage);

        return Encoding.UTF8.GetString(text.ToArray());
    }
}
