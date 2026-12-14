using Planetarium.Core.Domain;

namespace Planetarium.Core.Repositories;

/// <summary>
/// Keys made while creating a system, saved in the same transaction as the system.
/// An existing licence or admin key is set on the instance itself (LicenceId, AdminKeySecret) instead.
/// </summary>
/// <param name="AdminKey">A new admin-key secret (already encrypted) for the system; null for none or an existing one.</param>
/// <param name="Licence">A new licence with the secret holding its key; null for none or an existing one.</param>
public sealed record NewSystemKeys(Secret? AdminKey = null, NewLicence? Licence = null);

/// <param name="Key">The secret with the licence key, already encrypted.</param>
public sealed record NewLicence(string Label, Secret Key);
