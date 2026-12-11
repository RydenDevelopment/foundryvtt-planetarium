using System.Text.Json;
using Planetarium.Core.Instances;
using Planetarium.Docker;

namespace Planetarium.Docker.Tests;

public class FoundryJoinDataTests
{
    [Fact]
    public void Both_date_formats_Foundry_sends_are_read()
    {
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 19, 0, 0, TimeSpan.Zero), FoundryJoinData.Date("2026-12-18T19:00:00.000Z"));
        Assert.Equal(new DateTimeOffset(2026, 12, 11, 16, 1, 10, TimeSpan.FromHours(1)),
            FoundryJoinData.Date("Fri Dec 11 2026 16:01:10 GMT+0100 (Central European Standard Time)"));
        Assert.Null(FoundryJoinData.Date(null));
        Assert.Null(FoundryJoinData.Date("not a date"));
    }

    [Fact]
    public void The_description_is_shown_as_text_never_as_markup()
    {
        Assert.Equal("Welcome to Barovia.\nBring a torch & a stake.",
            FoundryJoinData.PlainText("<p>Welcome to <strong>Barovia</strong>.</p><p>Bring a torch &amp; a stake.</p><script>alert(1)</script>"));
        Assert.Null(FoundryJoinData.PlainText("<p> </p>"));
        Assert.Null(FoundryJoinData.PlainText(null));
    }

    [Fact]
    public void Users_keep_only_name_role_and_online_with_the_gm_first()
    {
        using var json = JsonDocument.Parse("""
            {
              "world": { "id": "curse-of-strahd", "title": "Curse of Strahd", "description": "", "nextSession": null,
                         "lastPlayed": "Fri Dec 11 2026 16:01:10 GMT+0100 (CET)", "background": "worlds/cos/bg.webp" },
              "users": [
                { "_id": "p1", "name": "Ireena", "role": 1, "hotbar": {} },
                { "_id": "gm", "name": "Gamemaster", "role": 4 }
              ],
              "activeUsers": ["gm"]
            }
            """);

        var details = FoundryJoinData.Parse(json.RootElement)!;

        Assert.Equal("Curse of Strahd", details.Title);
        Assert.Null(details.Description);
        Assert.Null(details.NextSession);
        Assert.Equal("worlds/cos/bg.webp", details.BackgroundPath);
        Assert.Equal(
            [new WorldUser("Gamemaster", WorldUserRole.Gamemaster, true), new WorldUser("Ireena", WorldUserRole.Player, false)],
            details.Users);
    }
}
