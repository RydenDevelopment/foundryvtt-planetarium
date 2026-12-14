using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Planetarium.Core.Instances;

namespace Planetarium.Docker;

/// <summary>
/// Reads what a Foundry server's join page shows about its running world (title, description, next
/// session, users and who is online) the way the page itself does: the "getJoinData" request over
/// Foundry's socket.io connection, which needs no sign-in. Nothing is stored.
/// </summary>
/// <remarks>
/// Every page visit creates a Foundry session that lives 24 hours, so one session per server is kept
/// and reused, and the answer is cached briefly so several open pages don't each ask. Foundry 13 takes the session from the "session"
/// query parameter, Foundry 14 from the cookie: both are sent.
/// </remarks>
public sealed partial class FoundryJoinData(IHttpClientFactory httpFactory, IOptions<DockerOptions> options)
{
    public const string HttpClientName = "foundry-join";

    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<string, string> sessions = new();
    private readonly ConcurrentDictionary<string, (WorldDetails Details, DateTime ReadUtc)> cache = new();

    /// <summary>The running world's details, or null if they can't be read. Never throws.</summary>
    public async Task<WorldDetails?> GetAsync(Uri baseAddress, string world, CancellationToken ct)
    {
        var key = $"{baseAddress}|{world}";
        if (cache.TryGetValue(key, out var cached) && DateTime.UtcNow - cached.ReadUtc < CacheFor)
        {
            return cached.Details;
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

                var details = await AskAsync(baseAddress, session, timeout.Token);
                if (details is not null)
                {
                    sessions[baseAddress.ToString()] = session;
                    cache[key] = (details, DateTime.UtcNow);
                    return details;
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

    /// <summary>The details, or null when Foundry doesn't know the session.</summary>
    private static async Task<WorldDetails?> AskAsync(Uri baseAddress, string session, CancellationToken ct)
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
                var details = Parse(reply.RootElement[0]);
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                return details;
            }
        }

        return null;
    }

    /// <summary>
    /// Turns Foundry's join data into <see cref="WorldDetails"/>. Only what the join page shows is kept;
    /// user documents are reduced to name, role and online.
    /// </summary>
    public static WorldDetails? Parse(JsonElement data)
    {
        if (!data.TryGetProperty("world", out var world) || world.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var active = data.TryGetProperty("activeUsers", out var a) && a.ValueKind == JsonValueKind.Array
            ? a.EnumerateArray().Select(e => e.GetString()).ToHashSet()
            : [];
        var users = data.TryGetProperty("users", out var u) && u.ValueKind == JsonValueKind.Array
            ? u.EnumerateArray()
                .Select(e => new WorldUser(
                    Text(e, "name") ?? "(no name)",
                    e.TryGetProperty("role", out var r) && r.TryGetInt32(out var role) && Enum.IsDefined((WorldUserRole)role)
                        ? (WorldUserRole)role
                        : WorldUserRole.None,
                    active.Contains(Text(e, "_id"))))
                .OrderByDescending(x => x.Role).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ToList()
            : [];

        return new WorldDetails(
            Text(world, "title") ?? Text(world, "id") ?? "",
            PlainText(Text(world, "description")),
            Date(Text(world, "nextSession")),
            Date(Text(world, "lastPlayed")),
            Text(world, "background"),
            users);
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
            ? v.GetString()
            : null;

    /// <summary>Foundry's description is HTML; only its text is shown, so no markup from it reaches the page.</summary>
    public static string? PlainText(string? html)
    {
        if (html is null)
        {
            return null;
        }

        var text = WebUtility.HtmlDecode(Tags().Replace(BlockEnds().Replace(Hidden().Replace(html, ""), "\n"), ""));
        text = Spaces().Replace(text, " ").Replace(" \n", "\n").Replace("\n ", "\n");
        text = BlankLines().Replace(text, "\n\n").Trim();
        return text.Length == 0 ? null : text;
    }

    /// <summary>
    /// ISO dates ("2026-12-18T19:00:00.000Z", nextSession) and JavaScript's Date.toString()
    /// ("Fri Dec 11 2026 16:01:10 GMT+0100 (Central European Standard Time)", lastPlayed).
    /// </summary>
    public static DateTimeOffset? Date(string? value)
    {
        if (value is null)
        {
            return null;
        }

        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var iso))
        {
            return iso;
        }

        var js = JsDate().Match(value);
        return js.Success && DateTimeOffset.TryParseExact(
            $"{js.Groups["date"].Value} {js.Groups["sign"].Value}{js.Groups["hh"].Value}:{js.Groups["mm"].Value}",
            "MMM dd yyyy HH:mm:ss zzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : null;
    }

    [GeneratedRegex(@"(?is)<(script|style)\b.*?</\1\s*>")]
    private static partial Regex Hidden();

    [GeneratedRegex(@"<[^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"(?i)<br\s*/?>|</(p|div|h[1-6]|li|blockquote)>")]
    private static partial Regex BlockEnds();

    [GeneratedRegex(@"[ \t\r\f\v]+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex BlankLines();

    [GeneratedRegex(@"^\w{3} (?<date>\w{3} \d{2} \d{4} \d{2}:\d{2}:\d{2}) GMT(?<sign>[+-])(?<hh>\d{2})(?<mm>\d{2})")]
    private static partial Regex JsDate();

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
