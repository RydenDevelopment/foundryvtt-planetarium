using System.Net;
using System.Text.RegularExpressions;
using Planetarium.Core.Instances;

namespace Planetarium.Docker;

/// <summary>
/// Logs in to foundryvtt.com the way the felddy/foundryvtt image does before a download (its authenticate.js):
/// read the CSRF token from the home page, post the login form, and accept the login when the site sets a
/// session cookie and links to the user's community page. Cookies are handled here, so the client is created
/// without a cookie store and without following redirects. The password is only sent to foundryvtt.com.
/// </summary>
public sealed partial class FoundryAccountCheck(HttpClient http) : IFoundryAccountCheck
{
    public static readonly Uri BaseUrl = new("https://foundryvtt.com/");

    private static readonly Uri LoginUrl = new(BaseUrl, "/auth/login/");

    public async Task<FoundryAccountCheckResult> CheckAsync(string username, string password, CancellationToken ct = default)
    {
        var cookies = new Dictionary<string, string>();
        try
        {
            using var home = await SendAsync(new HttpRequestMessage(HttpMethod.Get, BaseUrl), cookies, ct);
            var token = home.IsSuccessStatusCode ? CsrfToken().Match(await home.Content.ReadAsStringAsync(ct)) : Match.Empty;
            if (!token.Success)
            {
                return FoundryAccountCheckResult.Unchecked;
            }

            var login = new HttpRequestMessage(HttpMethod.Post, LoginUrl)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["csrfmiddlewaretoken"] = token.Groups["token"].Value,
                    ["next"] = "/",
                    ["username"] = username,
                    ["password"] = password,
                }),
            };
            var response = await SendAsync(login, cookies, ct);

            // A successful login redirects; follow a few hops to the page that greets the user.
            for (var hop = 0; hop < 3 && response.StatusCode is HttpStatusCode.Found or HttpStatusCode.SeeOther
                     && response.Headers.Location is { } location; hop++)
            {
                response.Dispose();
                response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, new Uri(BaseUrl, location)), cookies, ct);
            }

            using (response)
            {
                // 403 is Django refusing the CSRF check, not the password: the login wasn't checked.
                if (response.StatusCode == HttpStatusCode.Forbidden || (int)response.StatusCode >= 500)
                {
                    return FoundryAccountCheckResult.Unchecked;
                }

                var page = await response.Content.ReadAsStringAsync(ct);
                return cookies.ContainsKey("sessionid") && CommunityLink().IsMatch(page)
                    ? FoundryAccountCheckResult.Valid
                    : FoundryAccountCheckResult.Invalid;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return FoundryAccountCheckResult.Unchecked;
        }
    }

    /// <summary>Sends with the cookies collected so far and the Referer Django's CSRF check wants; keeps new cookies.</summary>
    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, Dictionary<string, string> cookies, CancellationToken ct)
    {
        request.Headers.Referrer = BaseUrl;
        if (cookies.Count > 0)
        {
            request.Headers.Add("Cookie", string.Join("; ", cookies.Select(c => $"{c.Key}={c.Value}")));
        }

        var response = await http.SendAsync(request, ct);
        if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            foreach (var setCookie in setCookies)
            {
                var pair = setCookie.Split(';', 2)[0].Split('=', 2);
                if (pair.Length == 2)
                {
                    cookies[pair[0].Trim()] = pair[1].Trim();
                }
            }
        }

        return response;
    }

    [GeneratedRegex(@"name=""csrfmiddlewaretoken""\s+value=""(?<token>[^""]+)""|value=""(?<token>[^""]+)""\s+name=""csrfmiddlewaretoken""")]
    private static partial Regex CsrfToken();

    [GeneratedRegex(@"href=""[^""]*/community/[^""]+""")]
    private static partial Regex CommunityLink();
}
