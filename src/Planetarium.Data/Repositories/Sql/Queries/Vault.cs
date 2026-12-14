namespace Planetarium.Data.Repositories.Sql.Queries;

/// <summary>
/// Read-only queries for the Vault page: licences with the systems that use them, and secrets with what
/// uses them. The counts for the pager are <see cref="LicenceQueries.Count"/> and <see cref="SecretQueries.Count"/>.
/// </summary>
public static class VaultQueries
{
    // The Vault's licence list, by label, with when its key was last set.
    // An inner JOIN is enough: key_secret is NOT NULL and a foreign key, so every licence has its secret.
    // SET @Skip = 0;
    // SET @Take = 50;
    public static string Licences => """
        SELECT l.id, l.label, l.key_secret, s.updated_utc AS key_updated_utc, l.created_utc
        FROM licences l
        JOIN secrets s ON s.name = l.key_secret
        ORDER BY l.label, l.id
        LIMIT @Take OFFSET @Skip;
        """;

    // The systems that use the licences on the same page. The derived table p picks that page of
    // licences again (same ORDER BY, LIMIT and OFFSET as Licences), so only their systems are read.
    // A licence used by two or more systems is shared.
    // SET @Skip = 0;
    // SET @Take = 50;
    public static string LicensedSystems => """
        SELECT i.licence_id, i.id, i.name, i.archived_utc
        FROM instances i
        JOIN (SELECT id
              FROM licences
              ORDER BY label, id
              LIMIT @Take OFFSET @Skip) p ON p.id = i.licence_id
        ORDER BY i.licence_id, i.name, i.id;
        """;

    // The Vault's key list: every secret and what uses it, by name. Never the value.
    // One LEFT JOIN per table that keeps a key in secrets. Each of those columns is UNIQUE, so a secret
    // matches at most one row per table and the joins can't repeat a secret.
    // CASE names the table that matched; a secret nothing uses gets NULL (shown as unused).
    // The foundryvtt.com login is two secrets with fixed names (FoundryAccount in C#), used by no table.
    // SET @Skip = 0;
    // SET @Take = 50;
    public static string Secrets => """
        SELECT s.name, s.updated_utc,
               CASE WHEN l.id IS NOT NULL THEN 'LicenceKey'
                    WHEN i.id IS NOT NULL THEN 'AdminKey'
                    WHEN d.id IS NOT NULL THEN 'DestinationCredentials'
                    WHEN t.id IS NOT NULL THEN 'NotificationTarget'
                    WHEN s.name IN ('foundryvtt.com username', 'foundryvtt.com password') THEN 'FoundryAccount'
               END AS used_for,
               COALESCE(l.label, i.name, d.name, t.name,
                        CASE WHEN s.name IN ('foundryvtt.com username', 'foundryvtt.com password')
                             THEN 'foundryvtt.com' END) AS used_by
        FROM secrets s
        LEFT JOIN licences l ON l.key_secret = s.name
        LEFT JOIN instances i ON i.admin_key_secret = s.name
        LEFT JOIN backup_destinations d ON d.credentials_secret = s.name
        LEFT JOIN notification_targets t ON t.target_secret = s.name
        ORDER BY s.name
        LIMIT @Take OFFSET @Skip;
        """;

    // Every key except licence keys (the Licences list has those) and the foundryvtt.com login (its own
    // section), each with what uses it, as in Secrets.
    // SET @Skip = 0;
    // SET @Take = 50;
    public static string Keys => """
        SELECT s.name, s.updated_utc,
               CASE WHEN i.id IS NOT NULL THEN 'AdminKey'
                    WHEN d.id IS NOT NULL THEN 'DestinationCredentials'
                    WHEN t.id IS NOT NULL THEN 'NotificationTarget'
               END AS used_for,
               COALESCE(i.name, d.name, t.name) AS used_by
        FROM secrets s
        LEFT JOIN instances i ON i.admin_key_secret = s.name
        LEFT JOIN backup_destinations d ON d.credentials_secret = s.name
        LEFT JOIN notification_targets t ON t.target_secret = s.name
        WHERE NOT EXISTS (SELECT 1 FROM licences l WHERE l.key_secret = s.name)
          AND s.name NOT IN ('foundryvtt.com username', 'foundryvtt.com password')
        ORDER BY s.name
        LIMIT @Take OFFSET @Skip;
        """;

    // The same filter, counted for the pager.
    public static string KeyCount => """
        SELECT COUNT(*)
        FROM secrets s
        WHERE NOT EXISTS (SELECT 1 FROM licences l WHERE l.key_secret = s.name)
          AND s.name NOT IN ('foundryvtt.com username', 'foundryvtt.com password');
        """;

    // Renaming a key: its name is the primary key that other tables point at, so a rename copies the row
    // under the new name, moves every reference, then deletes the old row (one transaction). The value
    // and its 'last set' time are copied unchanged.
    // SET @OldName = 'Main admin password';
    // SET @NewName = 'Shared admin password';
    public static string CopyKey => """
        INSERT INTO secrets (name, value_encrypted, updated_utc)
        SELECT @NewName, value_encrypted, updated_utc
        FROM secrets
        WHERE name = @OldName;
        """;

    public static string MoveAdminKeyReferences => """
        UPDATE instances SET admin_key_secret = @NewName WHERE admin_key_secret = @OldName;
        """;

    public static string MoveLicenceKeyReferences => """
        UPDATE licences SET key_secret = @NewName WHERE key_secret = @OldName;
        """;

    public static string MoveDestinationReferences => """
        UPDATE backup_destinations SET credentials_secret = @NewName WHERE credentials_secret = @OldName;
        """;

    public static string MoveNotificationReferences => """
        UPDATE notification_targets SET target_secret = @NewName WHERE target_secret = @OldName;
        """;

    // The secret that holds a licence's key, to delete it with the licence.
    // SET @Id = 1;
    public static string LicenceKeySecret => """
        SELECT key_secret
        FROM licences
        WHERE id = @Id;
        """;
}
