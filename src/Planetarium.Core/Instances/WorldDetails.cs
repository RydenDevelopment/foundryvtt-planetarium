namespace Planetarium.Core.Instances;

/// <summary>
/// What a Foundry server's join page shows about its running world, read live (not stored).
/// </summary>
/// <param name="Title">The world's title.</param>
/// <param name="Description">The description as plain text (Foundry stores HTML), or null if empty.</param>
/// <param name="NextSession">The next session the GM set, or null.</param>
/// <param name="LastPlayed">When the world was last launched, or null.</param>
/// <param name="BackgroundPath">The join page's background image, relative to the server, or null.</param>
/// <param name="Users">The world's user accounts, GM included.</param>
public sealed record WorldDetails(
    string Title,
    string? Description,
    DateTimeOffset? NextSession,
    DateTimeOffset? LastPlayed,
    string? BackgroundPath,
    IReadOnlyList<WorldUser> Users);

/// <param name="Online">True while the user is connected to the world.</param>
public sealed record WorldUser(string Name, WorldUserRole Role, bool Online);

/// <summary>Foundry's user roles (CONST.USER_ROLES).</summary>
public enum WorldUserRole { None = 0, Player = 1, Trusted = 2, Assistant = 3, Gamemaster = 4 }
