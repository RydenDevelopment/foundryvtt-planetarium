namespace Planetarium.Core.Instances;

/// <summary>Checks a foundryvtt.com login before it is saved, by logging in the way the Foundry image does.</summary>
public interface IFoundryAccountCheck
{
    Task<FoundryAccountCheckResult> CheckAsync(string username, string password, CancellationToken ct = default);
}

public enum FoundryAccountCheckResult
{
    /// <summary>foundryvtt.com accepted the login.</summary>
    Valid,

    /// <summary>foundryvtt.com refused the login: wrong username or password.</summary>
    Invalid,

    /// <summary>foundryvtt.com couldn't be reached, or its login page changed, so the login wasn't checked.</summary>
    Unchecked,
}
