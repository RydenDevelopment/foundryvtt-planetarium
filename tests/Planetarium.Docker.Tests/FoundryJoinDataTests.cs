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

public class DockerWorldSourceTests
{
    [Fact]
    public void A_world_json_line_is_read_with_text_description_and_dates()
    {
        var world = DockerWorldSource.Parse("""
            {"id":"sword-coast","title":"Sword Coast","system":"dnd5e","systemVersion":"6.1.2","description":"<p>This is a <em>Sword Coast</em> World!</p>","nextSession":"2027-01-01T19:19:00.000Z","lastPlayed":"Fri Dec 11 2026 16:19:41 GMT+0100 (Central European Standard Time)","background":null}
            """)!;

        Assert.Equal(("sword-coast", "Sword Coast", "dnd5e", "6.1.2"), (world.FoundryId, world.Title, world.GameSystem, world.GameSystemVersion));
        Assert.Equal("This is a Sword Coast World!", world.Description);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 19, 19, 0, TimeSpan.Zero), world.NextSession);
        Assert.Equal(new DateTimeOffset(2026, 12, 11, 16, 19, 41, TimeSpan.FromHours(1)), world.LastPlayed);
        Assert.Null(world.BackgroundPath);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"title":"No id"}""")]
    public void Lines_without_a_world_are_skipped(string line) => Assert.Null(DockerWorldSource.Parse(line));
}
