namespace Planetarium.Core.Instances;

/// <summary>
/// The foundryvtt.com login that new servers download Foundry with. Kept in the Vault as two secrets with
/// these fixed names (the only secret names Planetarium picks itself).
/// </summary>
public static class FoundryAccount
{
    public const string UsernameSecret = "foundryvtt.com username";

    public const string PasswordSecret = "foundryvtt.com password";
}
