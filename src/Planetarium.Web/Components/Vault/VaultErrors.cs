using Planetarium.Data;
using Planetarium.Data.Security;

namespace Planetarium.Web.Components.Vault;

/// <summary>Turns a failed Vault change into a sentence for the page. Never includes a secret value.</summary>
internal static class VaultErrors
{
    /// <param name="duplicate">What to say when a name or label is taken.</param>
    /// <param name="inUse">What to say when something still uses the row.</param>
    public static string Describe(Exception exception, string duplicate, string inUse) => exception switch
    {
        SecretUnreadableException unreadable => unreadable.Message,
        _ => DbConstraint.Classify(exception) switch
        {
            ConstraintViolation.Duplicate => duplicate,
            ConstraintViolation.ForeignKey => inUse,
            _ => "The change couldn't be saved. Nothing was changed.",
        },
    };
}
