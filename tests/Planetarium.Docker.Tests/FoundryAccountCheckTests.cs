using System.Net;
using Planetarium.Core.Instances;

namespace Planetarium.Docker.Tests;

/// <summary>The login check against a fake foundryvtt.com that answers like the real one.</summary>
public class FoundryAccountCheckTests
{
    private const string HomePage = """
        <form method="post" action="/auth/login/">
          <input type="hidden" name="csrfmiddlewaretoken" value="form-token">
          <input name="username"><input name="password" type="password">
        </form>
        """;

    private const string WelcomePage = """<div id="login-welcome"><a href="/community/gm-name">gm-name</a></div>""";

    [Fact]
    public async Task A_login_the_site_accepts_is_valid()
    {
        var site = new FakeSite(acceptLogin: true);

        var result = await new FoundryAccountCheck(new HttpClient(site)).CheckAsync("gm@example.com", "right");

        Assert.Equal(FoundryAccountCheckResult.Valid, result);
        // The login form carried the CSRF token, its cookie and the Referer Django checks.
        Assert.Contains("csrfmiddlewaretoken=form-token", site.LoginBody);
        Assert.Contains("username=gm%40example.com", site.LoginBody);
        Assert.Equal("csrftoken=cookie-token", site.LoginCookie);
        Assert.Equal(FoundryAccountCheck.BaseUrl, site.LoginReferrer);
    }

    [Fact]
    public async Task A_login_the_site_refuses_is_invalid()
    {
        var result = await new FoundryAccountCheck(new HttpClient(new FakeSite(acceptLogin: false))).CheckAsync("gm", "wrong");

        Assert.Equal(FoundryAccountCheckResult.Invalid, result);
    }

    [Fact]
    public async Task An_unreachable_site_leaves_the_login_unchecked()
    {
        var result = await new FoundryAccountCheck(new HttpClient(new FakeSite(acceptLogin: true) { Down = true })).CheckAsync("gm", "right");

        Assert.Equal(FoundryAccountCheckResult.Unchecked, result);
    }

    [Fact]
    public async Task A_refused_csrf_check_leaves_the_login_unchecked()
    {
        var site = new FakeSite(acceptLogin: true) { CsrfRefused = true };

        var result = await new FoundryAccountCheck(new HttpClient(site)).CheckAsync("gm", "right");

        Assert.Equal(FoundryAccountCheckResult.Unchecked, result);
    }

    [Fact]
    public async Task A_changed_login_page_leaves_the_login_unchecked()
    {
        var site = new FakeSite(acceptLogin: true) { Home = "<p>No form here</p>" };

        var result = await new FoundryAccountCheck(new HttpClient(site)).CheckAsync("gm", "right");

        Assert.Equal(FoundryAccountCheckResult.Unchecked, result);
    }

    private sealed class FakeSite(bool acceptLogin) : HttpMessageHandler
    {
        public bool Down { get; init; }

        public bool CsrfRefused { get; init; }

        public string Home { get; init; } = HomePage;

        public string? LoginBody { get; private set; }

        public string? LoginCookie { get; private set; }

        public Uri? LoginReferrer { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (Down)
            {
                throw new HttpRequestException("No route to host");
            }

            var path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Get && path == "/")
            {
                var signedIn = request.Headers.TryGetValues("Cookie", out var c) && c.Any(v => v.Contains("sessionid="));
                var home = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(signedIn ? WelcomePage : Home) };
                home.Headers.Add("Set-Cookie", "csrftoken=cookie-token; Path=/; SameSite=Lax");
                return home;
            }

            if (request.Method == HttpMethod.Post && path == "/auth/login/")
            {
                LoginBody = await request.Content!.ReadAsStringAsync(ct);
                LoginCookie = string.Join("; ", request.Headers.GetValues("Cookie"));
                LoginReferrer = request.Headers.Referrer;
                if (CsrfRefused)
                {
                    return new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("CSRF verification failed.") };
                }

                if (!acceptLogin)
                {
                    // Django shows the form again, with an error and no session.
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(HomePage) };
                }

                var redirect = new HttpResponseMessage(HttpStatusCode.Found);
                redirect.Headers.Location = new Uri("/", UriKind.Relative);
                redirect.Headers.Add("Set-Cookie", "sessionid=session; Path=/; HttpOnly");
                return redirect;
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }
}
